using Bunit;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>Os atalhos da Equipe na agenda (plano do 1.9, decisão 4).</summary>
public class AgendaDaEquipeTests : ContextoDaAgenda
{
    private IRenderedComponent<Agenda> Abrir(Papel papel, string consulta = "")
    {
        ComSessao(NovaResposta(papel));
        return AbrirAgenda(consulta);
    }

    [Theory]
    [InlineData(Papel.Equipe)]
    [InlineData(Papel.Coordenacao)]
    public void A_equipe_e_a_coordenacao_veem_os_links_da_maquina_aberta(Papel papel)
    {
        var tela = Abrir(papel, $"?maquina={Fdm2}");

        var links = tela.FindAll(".atalhos a");
        Assert.Equal(["Reservas desta máquina", "Manutenções desta máquina"], links.Select(a => a.TextContent));
        Assert.Equal($"reservas?maquina={Fdm2}", links[0].GetAttribute("href"));
        Assert.Equal($"manutencoes?maquina={Fdm2}", links[1].GetAttribute("href"));
    }

    [Fact]
    public void O_usuario_nao_ve_os_links()
    {
        var tela = Abrir(Papel.Usuario, $"?maquina={Fdm2}");

        Assert.Empty(tela.FindAll(".atalhos"));
        Assert.DoesNotContain("Reservas desta máquina", tela.Markup);
        Assert.DoesNotContain("Manutenções desta máquina", tela.Markup);
    }
}
