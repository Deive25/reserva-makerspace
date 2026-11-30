using System.Security.Claims;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>A regra "é da Equipe" que o código das páginas consulta (a Coordenação conta como Equipe).</summary>
public class PapeisTests
{
    private static ClaimsPrincipal Pessoa(params string[] papeis) =>
        new(new ClaimsIdentity(papeis.Select(p => new Claim(ClaimTypes.Role, p)), authenticationType: "teste"));

    [Theory]
    [InlineData(nameof(Papel.Equipe), true)]
    [InlineData(nameof(Papel.Coordenacao), true)]
    [InlineData(nameof(Papel.Usuario), false)]
    public void EhDaEquipe_vale_para_a_Equipe_e_a_Coordenacao(string papel, bool esperado) =>
        Assert.Equal(esperado, Papeis.EhDaEquipe(Pessoa(papel)));

    [Fact]
    public void EhDaEquipe_nao_vale_sem_papel_nem_sem_sessao()
    {
        Assert.False(Papeis.EhDaEquipe(Pessoa()));
        Assert.False(Papeis.EhDaEquipe(new ClaimsPrincipal(new ClaimsIdentity())));
    }
}
