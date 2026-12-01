using System.Net;
using System.Net.Http.Headers;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Web.Comunicacao;

/// <summary>
/// Põe o <c>Authorization: Bearer</c> em toda chamada autenticada e trata o 401: marca a sessão como expirada e a limpa. Quem leva ao
/// login (com o aviso "Sua sessão expirou.") é o <c>RedirecionarParaLogin</c>, que reage à sessão: um redirecionamento só
/// (plano do 1.8, decisão 5). O <c>POST /auth/login</c> e o <c>/auth/demo</c> não são chamadas autenticadas:
/// não leva o token e o 401 dele é só "senha errada".
/// </summary>
public sealed class ManipuladorDaSessao(ServicoDeSessao sessao) : DelegatingHandler
{
    public const string RotaDoLogin = "auth/login";

    /// <summary>O <c>POST /auth/demo</c> (modo demonstração) também é uma entrada: sem token e sem tratar o 401.</summary>
    public const string RotaDaDemonstracao = "auth/demo";

    /// <summary>O parâmetro do <c>/login</c> que mostra o aviso de sessão expirada.</summary>
    public const string MotivoSessaoExpirada = "sessao-expirada";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
    {
        var autenticada = !EhEntrada(pedido);
        if (autenticada)
        {
            var atual = await sessao.ObterAsync();
            if (atual is not null)
            {
                pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", atual.Token);
            }
        }

        var resposta = await base.SendAsync(pedido, cancelamento);

        if (autenticada && resposta.StatusCode == HttpStatusCode.Unauthorized)
        {
            await sessao.ExpirarAsync();
        }

        return resposta;
    }

    private static bool EhEntrada(HttpRequestMessage pedido) =>
        pedido.Method == HttpMethod.Post
        && pedido.RequestUri is { } uri
        && (TerminaEm(uri, RotaDoLogin) || TerminaEm(uri, RotaDaDemonstracao));

    private static bool TerminaEm(Uri uri, string rota) =>
        uri.AbsolutePath.TrimEnd('/').EndsWith("/" + rota, StringComparison.OrdinalIgnoreCase);
}
