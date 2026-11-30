using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Layout;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>O menu por papel (item 1 do Foco do plano do 1.9, decisão 2).</summary>
public class MenuPorPapelTests : ContextoDoWeb
{
    private static readonly string[] DoUsuario = ["Agenda", "Minhas reservas"];
    private static readonly string[] DaEquipe = [.. DoUsuario, "Reservas", "Treinamentos", "Manutenções"];
    private static readonly string[] DaCoordenacao = [.. DaEquipe, "Máquinas", "Pessoas"];

    private IRenderedComponent<MainLayout> AbrirLayout(Papel? papel)
    {
        if (papel is { } p)
        {
            ComSessao(NovaResposta(p));
        }

        var layout = Render<MainLayout>(parametros => parametros.Add(l => l.Body, "<p>Corpo</p>"));
        if (papel is not null)
        {
            layout.WaitForElement(".nav");
        }

        return layout;
    }

    private static string[] Links(IRenderedComponent<MainLayout> layout) =>
        [.. layout.FindAll(".nav a").Select(a => a.TextContent)];

    [Fact]
    public void O_usuario_so_ve_agenda_e_minhas_reservas()
    {
        Assert.Equal(DoUsuario, Links(AbrirLayout(Papel.Usuario)));
    }

    [Fact]
    public void A_equipe_ve_os_seus_links_e_nao_os_da_coordenacao()
    {
        Assert.Equal(DaEquipe, Links(AbrirLayout(Papel.Equipe)));
    }

    [Fact]
    public void A_coordenacao_ve_todos_os_sete_links_nas_rotas_certas()
    {
        var layout = AbrirLayout(Papel.Coordenacao);

        Assert.Equal(DaCoordenacao, Links(layout));
        Assert.Equal(
            ["agenda", "minhas-reservas", "reservas", "treinamentos", "manutencoes", "maquinas", "pessoas"],
            layout.FindAll(".nav a").Select(a => a.GetAttribute("href")!.Split('/').Last()));
    }

    [Fact]
    public void Sem_sessao_nao_ha_menu()
    {
        var layout = AbrirLayout(papel: null);

        Assert.Empty(layout.FindAll(".nav"));
    }

    [Fact]
    public async Task Quando_o_proprio_papel_muda_o_menu_muda_na_hora()
    {
        var layout = AbrirLayout(Papel.Coordenacao);
        Assert.Equal(DaCoordenacao, Links(layout));
        var sessao = Services.GetRequiredService<ServicoDeSessao>();
        var atual = (await sessao.ObterAsync())!.Usuario;

        await sessao.AtualizarUsuarioAsync(atual with { Papel = Papel.Usuario });

        layout.WaitForAssertion(() => Assert.Equal(DoUsuario, Links(layout)));
    }
}
