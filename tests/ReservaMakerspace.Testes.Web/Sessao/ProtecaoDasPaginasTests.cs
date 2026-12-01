using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>
/// O app inteiro (roteador, layout, páginas): quem não tem sessão vai para o login, o login abre a agenda, a sessão
/// vencida ou derrubada por um 401 volta ao login, e "Sair" limpa tudo (itens 1 e 3 do Foco do plano do 1.8).
/// </summary>
public class ProtecaoDasPaginasTests : ContextoDoWeb
{
    private IRenderedComponent<App> Abrir(string caminho)
    {
        Navegacao.NavigateTo(caminho);
        return Render<App>();
    }

    [Theory]
    [InlineData("/agenda")]
    [InlineData("/minhas-reservas")]
    [InlineData("/")]
    public void Sem_sessao_as_paginas_protegidas_levam_ao_login(string caminho)
    {
        var app = Abrir(caminho);

        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
        Assert.Equal("Entrar", app.Find("h1").TextContent);
        // A página protegida não chegou a aparecer.
        Assert.DoesNotContain("Minhas reservas</h1>", app.Markup);
        Assert.Empty(Api.Pedidos);
    }

    [Fact]
    public void Depois_do_login_o_painel_abre_com_o_cabecalho_do_usuario()
    {
        Api.Responder = _ => Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, NovaResposta(nome: "Ana Aluna")));
        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));

        app.Find("#email").Change("ana@teste.example");
        app.Find("#senha").Change("uma-senha-bem-longa");
        app.Find("form").Submit();

        // O destino depois do login é o painel, na raiz (plano do 1.10, decisão 5).
        app.WaitForAssertion(() => Assert.Equal("/", Caminho));
        app.WaitForAssertion(() => Assert.Equal("Olá, Ana", app.Find("h1").TextContent));
        Assert.Contains("Ana Aluna", app.Find(".usuario").TextContent);
        Assert.Equal(["Início", "Agenda", "Minhas reservas"], app.FindAll(".nav a").Select(a => a.TextContent));
    }

    [Fact]
    public void Com_sessao_valida_a_agenda_abre_direto()
    {
        ComSessao();

        var app = Abrir("/agenda");

        app.WaitForAssertion(() => Assert.Equal("Agenda", app.Find("h1").TextContent));
        Assert.Equal("/agenda", Caminho);
    }

    [Fact]
    public void Sessao_com_expiraEm_no_passado_ao_abrir_leva_ao_login_e_limpa_o_armazenamento()
    {
        ComSessao(NovaResposta(expiraEm: AgoraInicial.AddSeconds(-1)));

        var app = Abrir("/agenda");

        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        Assert.Empty(Armazenamento.Valores);
    }

    [Fact]
    public void Sessao_com_expiraEm_igual_ao_agora_ja_esta_vencida()
    {
        ComSessao(NovaResposta(expiraEm: AgoraInicial));

        var app = Abrir("/minhas-reservas");

        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        Assert.Empty(Armazenamento.Valores);
    }

    [Fact]
    public void Sessao_que_vence_um_segundo_depois_ainda_vale()
    {
        ComSessao(NovaResposta(expiraEm: AgoraInicial.AddSeconds(1)));

        var app = Abrir("/agenda");

        app.WaitForAssertion(() => Assert.Equal("Agenda", app.Find("h1").TextContent));
        Assert.Single(Armazenamento.Valores);
    }

    [Fact]
    public void O_relogio_decide_a_validade_ao_abrir_a_pagina()
    {
        ComSessao(NovaResposta(expiraEm: AgoraInicial.AddMinutes(60)));
        Relogio.Advance(TimeSpan.FromMinutes(61));

        var app = Abrir("/agenda");

        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
    }

    [Fact]
    public void Valor_ilegivel_no_armazenamento_vale_como_sem_sessao()
    {
        Armazenamento.Definir(ServicoDeSessao.Chave, "isto não é JSON");

        var app = Abrir("/agenda");

        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
        Assert.Empty(Armazenamento.Valores);
    }

    [Fact]
    public async Task Um_401_no_meio_da_tela_leva_ao_login_com_o_aviso_e_limpa_a_sessao()
    {
        ComSessao();
        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal("Agenda", app.Find("h1").TextContent));
        // A API passa a recusar o token só depois de a tela abrir (a agenda de verdade já faz pedidos ao abrir).
        Api.Responder = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));

        // Qualquer chamada autenticada que a tela faça e a API recuse.
        var http = Services.GetRequiredService<HttpClient>();
        var resposta = await http.GetAsync("me/reservas", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        app.WaitForAssertion(() => Assert.Equal("/login?motivo=sessao-expirada", Caminho));
        app.WaitForAssertion(() => Assert.Contains("Sua sessão expirou. Entre de novo.", app.Markup));
        Assert.Empty(Armazenamento.Valores);
        // O cabeçalho do usuário saiu junto com a sessão.
        Assert.Empty(app.FindAll(".usuario"));
    }

    [Fact]
    public void Sem_o_parametro_o_login_nao_mostra_o_aviso_de_sessao_expirada()
    {
        var app = Abrir("/login");

        Assert.DoesNotContain("Sua sessão expirou", app.Markup);
    }

    [Fact]
    public void Sair_limpa_o_armazenamento_e_volta_ao_login()
    {
        ComSessao();
        var app = Abrir("/agenda");
        app.WaitForAssertion(() => Assert.Equal("Agenda", app.Find("h1").TextContent));

        app.Find("button.sair").Click();

        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
        Assert.Empty(Armazenamento.Valores);
        app.WaitForAssertion(() => Assert.Empty(app.FindAll(".usuario")));
        // Voltar à agenda não funciona mais.
        Navegacao.NavigateTo("/agenda");
        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
    }
}
