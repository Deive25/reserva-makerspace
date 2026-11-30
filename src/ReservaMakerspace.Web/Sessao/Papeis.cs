using System.Security.Claims;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Web.Sessao;

/// <summary>
/// Os papéis das páginas, num lugar só, para o <c>[Authorize(Roles = ...)]</c> e o menu (plano do 1.9, decisão 2). Os papéis
/// são cumulativos: <c>Roles</c> aceita qualquer um da lista, então a Coordenação entra onde a Equipe entra. Os nomes
/// vêm do enum <see cref="Papel"/>, o mesmo que a claim de papel leva (<see cref="ProvedorDeAutenticacao"/>).
/// </summary>
public static class Papeis
{
    /// <summary>Equipe ou Coordenação.</summary>
    public const string Equipe = nameof(Papel.Equipe) + "," + nameof(Papel.Coordenacao);

    /// <summary>Só a Coordenação.</summary>
    public const string Coordenacao = nameof(Papel.Coordenacao);

    /// <summary>O papel que o selo do cabeçalho mostra: o maior da pessoa ("Coordenação", "Equipe" ou "Usuário").</summary>
    public static string Rotulo(ClaimsPrincipal pessoa) =>
        pessoa.IsInRole(nameof(Papel.Coordenacao)) ? "Coordenação"
        : pessoa.IsInRole(nameof(Papel.Equipe)) ? "Equipe"
        : "Usuário";

    /// <summary>Equipe ou Coordenação: a mesma regra do <see cref="Equipe"/>, para o código que decide em vez de proteger uma página.</summary>
    public static bool EhDaEquipe(ClaimsPrincipal pessoa) =>
        pessoa.IsInRole(nameof(Papel.Equipe)) || pessoa.IsInRole(nameof(Papel.Coordenacao));
}
