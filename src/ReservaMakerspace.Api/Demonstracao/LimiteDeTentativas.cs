using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using ReservaMakerspace.Api.Erros;

namespace ReservaMakerspace.Api.Demonstracao;

/// <summary>
/// Limite de tentativas em <c>POST /auth/login</c>, <c>/auth/cadastro</c> e <c>/auth/demo</c> (plano do 1.11,
/// decisão 7): uma janela fixa por IP, com o <c>RateLimiter</c> que já vem no ASP.NET Core. Fica na memória porque há
/// uma instância só (o ADR registra a troca por um limite distribuído se houver mais).
/// </summary>
public static class LimiteDeTentativas
{
    /// <summary>Nome da política, usado em <c>[EnableRateLimiting]</c> nas três rotas.</summary>
    public const string Politica = "tentativas";

    private const string IpDesconhecido = "desconhecido";

    public static IServiceCollection AdicionarLimiteDeTentativas(this IServiceCollection servicos, IConfiguration configuracao)
    {
        var porMinuto = Math.Max(1, configuracao.GetValue("LimiteDeTentativas:PorMinuto", 10));
        // A janela só muda nos testes, para não esperar um minuto inteiro até a liberação.
        var janela = TimeSpan.FromSeconds(Math.Max(1, configuracao.GetValue("LimiteDeTentativas:JanelaEmSegundos", 60)));

        servicos.AddRateLimiter(opcoes =>
        {
            opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opcoes.AddPolicy(Politica, contexto =>
                // O IP é nulo no TestServer; todos caem na mesma partição, o que ainda limita. Atrás do proxy do Render
                // o IP real vem do X-Forwarded-For (ASPNETCORE_FORWARDEDHEADERS_ENABLED), sem código aqui.
                RateLimitPartition.GetFixedWindowLimiter(
                    contexto.Connection.RemoteIpAddress?.ToString() ?? IpDesconhecido,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = porMinuto,
                        Window = janela,
                        QueueLimit = 0,
                    }));
            opcoes.OnRejected = async (contexto, cancelamento) =>
            {
                var http = contexto.HttpContext;
                var espera = contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? retryAfter
                    : janela;
                var segundos = Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds));
                http.Response.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);

                // O IP no log serve para conferir, uma vez em produção, que é o do visitante e não o do proxy.
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("LimiteDeTentativas")
                    .LogWarning(
                        "Limite de tentativas estourado pelo IP {Ip} em {Rota}.",
                        http.Connection.RemoteIpAddress?.ToString() ?? IpDesconhecido,
                        http.Request.Path.Value);

                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                var problemas = http.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemas.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = TitulosDeErro.Para(StatusCodes.Status429TooManyRequests),
                        Detail = "Muitas tentativas seguidas. Aguarde um pouco e tente de novo.",
                    },
                });
            };
        });
        return servicos;
    }
}
