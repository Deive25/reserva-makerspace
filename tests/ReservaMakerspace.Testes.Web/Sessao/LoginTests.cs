using System.Net;
using System.Text.Json;
using Bunit;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Comunicacao;
using ReservaMakerspace.Web.Pages;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>A tela de login (item 2 do Foco do plano do 1.8).</summary>
public class LoginTests : ContextoDoWeb
{
    private IRenderedComponent<Login> Abrir() => Render<Login>();

    private static void Preencher(IRenderedComponent<Login> tela, string email, string senha)
    {
        tela.Find("#email").Change(email);
        tela.Find("#senha").Change(senha);
    }

    private static string Texto(IRenderedComponent<Login> tela) => tela.Markup;

    [Fact]
    public void Tem_um_label_para_cada_campo()
    {
        var tela = Abrir();

        Assert.Equal("E-mail", tela.Find("label[for=email]").TextContent);
        Assert.Equal("Senha", tela.Find("label[for=senha]").TextContent);
        Assert.Equal("password", tela.Find("#senha").GetAttribute("type"));
    }

    [Fact]
    public void A_tela_tem_um_unico_h1_Entrar_e_a_frase_do_tapete_num_paragrafo()
    {
        var tela = Abrir();

        Assert.Equal("Entrar", Assert.Single(tela.FindAll("h1")).TextContent);
        Assert.Contains(
            tela.FindAll("p"), p => p.TextContent == "As máquinas do makerspace, na hora certa.");
        // Os três pontos do tapete e a régua decorativa.
        Assert.Equal(3, tela.FindAll(".login-tapete li").Count);
        Assert.Equal("true", tela.Find(".regua").GetAttribute("aria-hidden"));
    }

    [Fact]
    public void Campos_vazios_mostram_as_mensagens_dos_Contratos_e_nao_chamam_a_API()
    {
        var tela = Abrir();

        tela.Find("form").Submit();

        var mensagens = tela.FindAll(".validation-message").Select(m => m.TextContent).ToList();
        Assert.Contains("Informe o e-mail.", mensagens);
        Assert.Contains("Informe a senha.", mensagens);
        Assert.Empty(Api.Pedidos);
    }

    [Fact]
    public void Senha_errada_mostra_a_mensagem_unica_e_nao_guarda_sessao()
    {
        Api.Responder = _ => Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.Unauthorized, new { title = "Não autenticado" }));
        var tela = Abrir();
        Preencher(tela, "ana@teste.example", "senha-errada");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("E-mail ou senha incorretos.", tela.Find("[role=alert]").TextContent));
        Assert.Empty(Armazenamento.Valores);
        Assert.Equal("/", Caminho);
        // A mensagem não diz qual dos dois estava errado.
        Assert.DoesNotContain("senha está", Texto(tela));
    }

    [Fact]
    public void API_fora_do_ar_mostra_a_mensagem_de_rede_e_o_botao_volta()
    {
        Api.Responder = _ => throw new HttpRequestException("sem rede");
        var tela = Abrir();
        Preencher(tela, "ana@teste.example", "qualquer-senha-longa");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("Não foi possível falar com o servidor.", tela.Find("[role=alert]").TextContent));
        Assert.False(tela.Find("button[type=submit]").HasAttribute("disabled"));
        Assert.Empty(Armazenamento.Valores);
    }

    [Fact]
    public void O_botao_fica_desligado_enquanto_o_pedido_esta_no_ar()
    {
        var liberar = new TaskCompletionSource<HttpResponseMessage>();
        Api.Responder = _ => liberar.Task;
        var tela = Abrir();
        Preencher(tela, "ana@teste.example", "qualquer-senha-longa");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.True(tela.Find("button[type=submit]").HasAttribute("disabled")));
        Assert.Equal("Entrando…", tela.Find("button[type=submit]").TextContent);

        liberar.SetResult(ManipuladorFalso.Json(HttpStatusCode.Unauthorized, new { }));

        tela.WaitForAssertion(() => Assert.False(tela.Find("button[type=submit]").HasAttribute("disabled")));
        Assert.Equal("Entrar", tela.Find("button[type=submit]").TextContent);
    }

    [Fact]
    public void Login_certo_manda_o_pedido_sem_Authorization_guarda_a_resposta_inteira_e_abre_o_painel()
    {
        // Mesmo com uma sessão antiga no armazenamento, o login não leva o token dela.
        ComSessao(NovaResposta(nome: "Sessão antiga"));
        var resposta = NovaResposta(Papel.Equipe, "Beto Equipe");
        Api.Responder = _ => Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, resposta));
        // O destino depois do login é o painel ("/", plano do 1.10, decisão 5); parte de "/login" para o teste enxergar a mudança.
        Navegacao.NavigateTo("/login");
        var tela = Abrir();
        Preencher(tela, "beto@teste.example", "uma-senha-bem-longa");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("/", Caminho));
        var pedido = Assert.Single(Api.Pedidos);
        Assert.Equal(HttpMethod.Post, pedido.Metodo);
        Assert.Equal("/auth/login", pedido.Caminho);
        Assert.Null(pedido.Autorizacao);
        using var corpo = JsonDocument.Parse(pedido.Corpo!);
        Assert.Equal("beto@teste.example", corpo.RootElement.GetProperty("email").GetString());
        Assert.Equal("uma-senha-bem-longa", corpo.RootElement.GetProperty("senha").GetString());

        // A RespostaDeLogin inteira vai para o armazenamento, com o papel como texto.
        var guardada = Armazenamento.Valores[ServicoDeSessao.Chave];
        Assert.Equal(resposta, JsonSerializer.Deserialize<RespostaDeLogin>(guardada, OpcoesDeJson.Padrao));
        Assert.Contains("\"papel\":\"Equipe\"", guardada);
    }

    [Fact]
    public void Resposta_inesperada_da_API_mostra_uma_mensagem_generica()
    {
        Api.Responder = _ => Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.InternalServerError, new { }));
        var tela = Abrir();
        Preencher(tela, "ana@teste.example", "qualquer-senha-longa");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("Não foi possível entrar agora. Tente de novo.", tela.Find("[role=alert]").TextContent));
        Assert.Empty(Armazenamento.Valores);
    }
}
