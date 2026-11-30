using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>
/// O aviso "Sua sessão expirou. Entre de novo." chega ao login em todo caminho de expiração, com o app inteiro:
/// 401 num pedido da própria página (a agenda ao trocar de semana, o catálogo ao abrir) e sessão vencida pelo relógio
/// com a tela aberta. "Sair" não mostra o aviso.
/// </summary>
public class AvisoDeSessaoExpiradaTests : ContextoDaAgenda
{
    private const string Aviso = "Sua sessão expirou. Entre de novo.";

    private IRenderedComponent<App> Abrir(string caminho)
    {
        Navegacao.NavigateTo(caminho);
        return Render<App>();
    }

    /// <summary>Responde 401 aos pedidos que a condição escolhe e o padrão da agenda aos outros.</summary>
    private void Recusar(Func<PedidoRegistrado, bool> quando)
    {
        var padrao = Api.Responder;
        Api.Responder = pedido => quando(pedido)
            ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized))
            : padrao(pedido);
    }

    private static bool EhAgenda(PedidoRegistrado pedido) => pedido.Caminho.EndsWith("/agenda", StringComparison.Ordinal);

    private static void TrocarDeSemana(IRenderedComponent<App> app) =>
        app.FindAll("button").First(b => b.TextContent == "›").Click();

    [Fact]
    public void O_401_da_agenda_na_troca_de_semana_termina_no_login_com_o_aviso()
    {
        ComSessao();
        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal(7, app.FindAll(".dia-col").Count));
        Recusar(EhAgenda);

        TrocarDeSemana(app);

        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        app.WaitForAssertion(() => Assert.Contains(Aviso, app.Markup));
        Assert.Empty(Armazenamento.Valores);
    }

    [Fact]
    public void O_401_do_catalogo_ao_abrir_a_agenda_termina_no_login_com_o_aviso()
    {
        ComSessao();
        Recusar(pedido => pedido.Caminho == "/tipos-de-equipamento");

        var app = Abrir("/agenda");

        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        app.WaitForAssertion(() => Assert.Contains(Aviso, app.Markup));
    }

    [Fact]
    public void A_sessao_vencida_pelo_relogio_com_a_tela_aberta_termina_no_login_com_o_aviso()
    {
        ComSessao();
        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal(7, app.FindAll(".dia-col").Count));
        // Como a API de verdade: sem token, 401.
        Recusar(pedido => pedido.Autorizacao is null);
        Relogio.Advance(TimeSpan.FromMinutes(61));

        TrocarDeSemana(app);

        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        app.WaitForAssertion(() => Assert.Contains(Aviso, app.Markup));
        Assert.Empty(Armazenamento.Valores);
    }

    [Fact]
    public void Sair_vai_ao_login_sem_o_aviso()
    {
        ComSessao();
        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal(7, app.FindAll(".dia-col").Count));

        app.Find("button.sair").Click();

        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
        Assert.DoesNotContain(Aviso, app.Markup);
    }

    [Fact]
    public void Sair_numa_pagina_sem_protecao_tambem_vai_ao_login()
    {
        // A página 404 não tem [Authorize], então o RedirecionarParaLogin não roda nela.
        ComSessao();
        var app = Abrir("/not-found");
        app.WaitForAssertion(() => Assert.Contains("Página não encontrada", app.Markup));

        app.Find("button.sair").Click();

        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
        Assert.DoesNotContain(Aviso, app.Markup);
        Assert.Empty(Armazenamento.Valores);
    }

    [Fact]
    public async Task Um_401_atrasado_depois_do_Sair_nao_traz_o_aviso()
    {
        ComSessao();
        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal(7, app.FindAll(".dia-col").Count));
        app.Find("button.sair").Click();
        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
        Recusar(_ => true);

        // Um pedido que já estava no ar quando a pessoa saiu e volta com 401.
        var http = Services.GetRequiredService<HttpClient>();
        await http.GetAsync("me/reservas", TestContext.Current.CancellationToken);

        Assert.Equal("/login", Caminho);
        Assert.DoesNotContain(Aviso, app.Markup);
    }

    [Fact]
    public void Entrar_de_novo_apaga_o_motivo_da_sessao_anterior()
    {
        ComSessao();
        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal(7, app.FindAll(".dia-col").Count));
        Recusar(EhAgenda);
        TrocarDeSemana(app);
        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        Api.Responder = pedido => Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, NovaResposta()));

        app.Find("#email").Change("ana@teste.example");
        app.Find("#senha").Change("uma-senha-bem-longa");
        app.Find("form").Submit();
        app.WaitForAssertion(() => Assert.StartsWith("/agenda", Caminho));
        app.Find("button.sair").Click();

        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
    }

    // A trava da Agenda (_catalogoTentado e _pedida) contra o laço de pedidos depois de um 401.
    [Fact]
    public async Task Um_401_no_catalogo_nao_faz_a_agenda_pedir_em_laco()
    {
        ComSessao();
        Recusar(pedido => pedido.Caminho.StartsWith("/tipos-de-equipamento", StringComparison.Ordinal)
            || pedido.Caminho == "/equipamentos");

        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        await Task.Delay(300, TestContext.Current.CancellationToken);

        Assert.Equal(1, Api.Pedidos.Count(p => p.Caminho == "/tipos-de-equipamento"));
        Assert.Equal(1, Api.Pedidos.Count(p => p.Caminho == "/equipamentos"));
        Assert.Empty(PedidosDeAgenda());
    }

    [Fact]
    public async Task Um_401_na_primeira_agenda_nao_faz_a_pagina_pedir_de_novo_em_laco()
    {
        ComSessao();
        Recusar(EhAgenda);

        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        await Task.Delay(300, TestContext.Current.CancellationToken);

        // A troca para /login refaz os parâmetros da página (maquina e semana somem da URL) antes de ela sair: o mesmo
        // pedido não sai de novo e o catálogo também não.
        Assert.Single(PedidosDeAgenda());
        Assert.Equal(1, Api.Pedidos.Count(p => p.Caminho == "/tipos-de-equipamento"));
    }
}
