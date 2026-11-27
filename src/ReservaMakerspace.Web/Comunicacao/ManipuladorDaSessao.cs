using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Web.Comunicacao;

/// <summary>
/// Põe o <c>Authorization: Bearer</c> em toda chamada autenticada e trata o 401: limpa a sessão e leva ao login com a
/// mensagem "Sua sessão expirou." (plano do 1.8, decisão 5). O <c>POST /auth/login</c> não é uma chamada autenticada:
/// não leva o token e o 401 dele é só "senha errada".
/// </summary>
public sealed class ManipuladorDaSessao(ServicoDeSessao sessao, NavigationManager navegacao) : DelegatingHandler
{
    public const string RotaDoLogin = "auth/login";

    /// <summary>O parâmetro do <c>/login</c> que mostra o aviso de sessão expirada.</summary>
    public const string MotivoSessaoExpirada = "sessao-expirada";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
    {
        var autenticada = !EhLogin(pedido);
        var comSessao = false;
        if (autenticada)
        {
            var atual = await sessao.ObterAsync();
            if (atual is not null)
            {
                pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", atual.Token);
                comSessao = true;
            }
        }

        var resposta = await base.SendAsync(pedido, cancelamento);

        if (autenticada && resposta.StatusCode == HttpStatusCode.Unauthorized)
        {
            await sessao.SairAsync();
            navegacao.NavigateTo(comSessao ? $"login?motivo={MotivoSessaoExpirada}" : "login");
        }

        return resposta;
    }

    private static bool EhLogin(HttpRequestMessage pedido) =>
        pedido.Method == HttpMethod.Post
        && pedido.RequestUri is { } uri
        && uri.AbsolutePath.TrimEnd('/').EndsWith("/" + RotaDoLogin, StringComparison.OrdinalIgnoreCase);
}
