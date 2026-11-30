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
}
