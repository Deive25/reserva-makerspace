using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReservaMakerspace.Web.Servidor;
using ReservaMakerspace.Web.Sessao;
using ReservaMakerspace.Web.Tempo;

namespace ReservaMakerspace.Web;

public static class ServicosDoWeb
{
    /// <summary>
    /// Os serviços do Web que não dependem do navegador: o relógio, o fuso, a sessão e a autenticação. O armazenamento da
    /// sessão e o <see cref="HttpClient"/> entram à parte (no <c>Program.cs</c> e nos testes), porque são o que muda.
    /// </summary>
    public static IServiceCollection AdicionarServicosDoWeb(this IServiceCollection servicos)
    {
        servicos.TryAddSingleton(TimeProvider.System);
        servicos.AddScoped<Horarios>();
        servicos.AddScoped<ServicoDeSessao>();
        // A situação do servidor da API (acordando, pronto): um só para o app inteiro, que a faixa e o login consultam.
        servicos.TryAddScoped(sp => new ServicoDoServidor(sp.GetRequiredService<HttpClient>(), sp.GetRequiredService<TimeProvider>()));
        servicos.AddScoped<ProvedorDeAutenticacao>();
        servicos.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<ProvedorDeAutenticacao>());
        servicos.AddAuthorizationCore();
        servicos.AddCascadingAuthenticationState();
        return servicos;
    }
}
