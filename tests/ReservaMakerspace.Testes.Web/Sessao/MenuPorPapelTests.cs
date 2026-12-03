using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Layout;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>
/// O menu por papel (item 1 do Foco do plano do 1.9, decisão 2) e o cabeçalho do 1.10 (item 6 do Foco): o link "Início" para
/// todos e o selo com o papel.
/// </summary>
public class MenuPorPapelTests : ContextoDoWeb
{
    private static readonly string[] DoUsuario = ["Início", "Agenda", "Minhas reservas"];
    private static readonly string[] DaEquipe = [.. DoUsuario, "Reservas", "Treinamentos", "Manutenções"];
    private static readonly string[] DaCoordenacao = [.. DaEquipe, "Máquinas e itens", "Pessoas"];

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
    public void A_coordenacao_ve_o_inicio_e_os_sete_links_nas_rotas_certas()
    {
        var layout = AbrirLayout(Papel.Coordenacao);

        Assert.Equal(DaCoordenacao, Links(layout));
        Assert.Equal(
            ["", "agenda", "minhas-reservas", "reservas", "treinamentos", "manutencoes", "maquinas", "pessoas"],
            layout.FindAll(".nav a").Select(a => a.GetAttribute("href")!.Split('/').Last()));
    }

    [Theory]
    [InlineData(Papel.Usuario)]
    [InlineData(Papel.Equipe)]
    [InlineData(Papel.Coordenacao)]
    public void O_inicio_e_o_primeiro_link_de_todos_os_papeis(Papel papel)
    {
        var links = Links(AbrirLayout(papel));

        Assert.Equal("Início", links[0]);
        Assert.Equal("Agenda", links[1]);
    }

    [Theory]
    [InlineData(Papel.Usuario, "Usuário")]
    [InlineData(Papel.Equipe, "Equipe")]
    [InlineData(Papel.Coordenacao, "Coordenação")]
    public void O_selo_mostra_o_papel_de_quem_entrou_ao_lado_do_nome(Papel papel, string esperado)
    {
        var layout = AbrirLayout(papel);

        var usuario = layout.Find(".usuario");
        Assert.Equal(esperado, usuario.QuerySelector(".papel")!.TextContent);
        Assert.Contains("Ana Aluna", usuario.TextContent);
        Assert.Equal("Sair", usuario.QuerySelector("button.sair")!.TextContent);
    }

    [Fact]
    public void O_inicio_so_fica_ativo_na_raiz_e_a_agenda_na_agenda()
    {
        ComSessao(NovaResposta(Papel.Usuario));
        Navegacao.NavigateTo("/agenda");
        var layout = Render<MainLayout>(parametros => parametros.Add(l => l.Body, "<p>Corpo</p>"));
        layout.WaitForElement(".nav");

        Assert.Equal(["Agenda"], layout.FindAll(".nav a.active").Select(a => a.TextContent));

        Navegacao.NavigateTo("/");

        layout.WaitForAssertion(() => Assert.Equal(["Início"], layout.FindAll(".nav a.active").Select(a => a.TextContent)));
    }

    [Fact]
    public void A_marca_aparece_e_a_regua_decorativa_fica_escondida_dos_leitores_de_tela()
    {
        var layout = AbrirLayout(Papel.Usuario);

        Assert.Contains("Reserva Makerspace", layout.Find(".marca").TextContent);
        Assert.Contains("Itec Park", layout.Find(".marca").TextContent);
        Assert.Equal("true", layout.Find(".regua").GetAttribute("aria-hidden"));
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
        Assert.Equal("Usuário", layout.Find(".usuario .papel").TextContent);
    }
}
