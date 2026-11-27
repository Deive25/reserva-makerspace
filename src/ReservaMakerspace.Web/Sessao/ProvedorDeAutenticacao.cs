using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using ReservaMakerspace.Contratos.Contas;

namespace ReservaMakerspace.Web.Sessao;

/// <summary>
/// Monta o usuário e o papel a partir da sessão guardada, sem decodificar o JWT: quem confere o token é a API
/// (plano do 1.8, decisão 5). A claim de papel leva o nome do enum (<c>Usuario</c>, <c>Equipe</c>, <c>Coordenacao</c>).
/// </summary>
public sealed class ProvedorDeAutenticacao : AuthenticationStateProvider, IDisposable
{
    private readonly ServicoDeSessao _sessao;

    public ProvedorDeAutenticacao(ServicoDeSessao sessao)
    {
        _sessao = sessao;
        _sessao.Mudou += AoMudar;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var sessao = await _sessao.ObterAsync();
        return new AuthenticationState(sessao is null ? new ClaimsPrincipal(new ClaimsIdentity()) : Montar(sessao.Usuario));
    }

    public void Dispose() => _sessao.Mudou -= AoMudar;

    private void AoMudar() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

    private static ClaimsPrincipal Montar(UsuarioResposta usuario)
    {
        var identidade = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
                new Claim(ClaimTypes.Name, usuario.Nome),
                new Claim(ClaimTypes.Email, usuario.Email),
                new Claim(ClaimTypes.Role, usuario.Papel.ToString()),
            ],
            authenticationType: "Sessao");
        return new ClaimsPrincipal(identidade);
    }
}
