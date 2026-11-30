using Bunit;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Layout;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>
/// O <c>NotAuthorized</c> do roteador separa quem não entrou (vai ao login) de quem entrou sem o papel (vê o aviso, sem
/// login e sem pedido à API). O teste do app inteiro, com uma página por papel, fica na tela de reservas.
/// </summary>
public class AcessoNegadoTests : ContextoDoWeb
{
    [Fact]
    public void Quem_entrou_sem_o_papel_ve_o_aviso_com_o_link_para_a_agenda_e_nao_vai_ao_login()
    {
        ComSessao(NovaResposta(Papel.Usuario));
        Navegacao.NavigateTo("/treinamentos");

        var tela = Render<AcessoNegado>();

        tela.WaitForAssertion(() => Assert.Contains("Esta página não é do seu papel.", tela.Markup));
        Assert.Equal("/treinamentos", Caminho);
        Assert.Equal("agenda", tela.Find("a").GetAttribute("href"));
        Assert.Equal("Voltar à agenda", tela.Find("a").TextContent);
        Assert.Empty(Api.Pedidos);
    }

    [Fact]
    public void Quem_nao_entrou_vai_ao_login_sem_ver_o_aviso()
    {
        Navegacao.NavigateTo("/treinamentos");

        var tela = Render<AcessoNegado>();

        tela.WaitForAssertion(() => Assert.Equal("/login", Caminho));
        Assert.DoesNotContain("Esta página não é do seu papel.", tela.Markup);
        Assert.Empty(Api.Pedidos);
    }

    [Fact]
    public void A_sessao_vencida_leva_ao_login_com_o_aviso_de_sessao_expirada()
    {
        ComSessao(NovaResposta(Papel.Equipe, expiraEm: AgoraInicial.AddSeconds(-1)));

        var tela = Render<AcessoNegado>();

        tela.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        Assert.DoesNotContain("Esta página não é do seu papel.", tela.Markup);
    }
}
