using System.Security.Claims;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Api.Autenticacao;

public static class PapelDeQuemPede
{
    /// <summary>
    /// O papel de quem faz o pedido. Vem do banco a cada pedido (<c>AplicarPapelAtualAsync</c>) e vira a claim "role";
    /// os papéis são cumulativos, então vale o maior.
    /// </summary>
    public static Papel PapelDoUsuario(this ClaimsPrincipal usuario) =>
        usuario.IsInRole(nameof(Papel.Coordenacao)) ? Papel.Coordenacao
        : usuario.IsInRole(nameof(Papel.Equipe)) ? Papel.Equipe
        : Papel.Usuario;
}
