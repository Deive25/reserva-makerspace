using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Comunicacao;
using ReservaMakerspace.Web.Pages;
using ReservaMakerspace.Web.Servidor;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>O bloco "Demonstração, sem senha" da tela de entrada (plano do 1.11, decisão 13).</summary>
public class DemonstracaoNoLoginTests : ContextoDoWeb
{
    private IRenderedComponent<Login> Abrir() => Render<Login>();

    private static IReadOnlyList<string> Botoes(IRenderedComponent<Login> tela) =>
        [.. tela.FindAll(".demo button").Select(b => b.TextContent.Trim())];

    [Fact]
    public void Sem_Demo_Ativa_o_bloco_nao_aparece()
    {
        var tela = Abrir();

        Assert.Empty(tela.FindAll(".demo"));
        Assert.DoesNotContain("Demonstração", tela.Markup);
    }

    [Fact]
    public void Com_Demo_Ativa_aparecem_os_tres_botoes_e_a_linha_do_sono()
    {
        ComDemoAtiva();

        var tela = Abrir();

        Assert.Equal("Demonstração, sem senha", tela.Find(".demo h2").TextContent);
        Assert.Equal(["Ana · Usuário", "Beto · Equipe", "Carla · Coordenação"], Botoes(tela));
        Assert.Contains(
            tela.FindAll(".demo p"),
            p => p.TextContent == "Os dados da demonstração voltam ao início quando o servidor dorme (15 min sem uso).");
        Assert.All(tela.FindAll(".demo button"), b => Assert.False(b.HasAttribute("disabled")));
    }

    [Theory]
    [InlineData(0, "Usuario", Papel.Usuario, "Ana Aluna")]
    [InlineData(1, "Equipe", Papel.Equipe, "Beto Bolsista")]
    [InlineData(2, "Coordenacao", Papel.Coordenacao, "Carla Coordenadora")]
    public void O_clique_chama_auth_demo_guarda_a_sessao_e_abre_o_painel(int botao, string papelNoCorpo, Papel papel, string nome)
    {
        ComDemoAtiva();
        // Mesmo com uma sessão antiga no armazenamento, a entrada na demonstração não leva o token dela.
        ComSessao(NovaResposta(nome: "Sessão antiga"));
        var resposta = NovaResposta(papel, nome);
        Api.Responder = _ => Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, resposta));
        Navegacao.NavigateTo("/login");
        var tela = Abrir();

        tela.FindAll(".demo button")[botao].Click();

        tela.WaitForAssertion(() => Assert.Equal("/", Caminho));
        var pedido = Assert.Single(Api.Pedidos);
        Assert.Equal(HttpMethod.Post, pedido.Metodo);
        Assert.Equal("/auth/demo", pedido.Caminho);
        Assert.Null(pedido.Autorizacao);
        using var corpo = JsonDocument.Parse(pedido.Corpo!);
        Assert.Equal(papelNoCorpo, corpo.RootElement.GetProperty("papel").GetString());
        var guardada = Armazenamento.Valores[ServicoDeSessao.Chave];
        Assert.Equal(resposta, JsonSerializer.Deserialize<RespostaDeLogin>(guardada, OpcoesDeJson.Padrao));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "Não foi possível entrar agora. Tente de novo.")]
    [InlineData(HttpStatusCode.NotFound, "Não foi possível entrar agora. Tente de novo.")]
    [InlineData(HttpStatusCode.TooManyRequests, "Muitas tentativas seguidas. Aguarde um minuto e tente de novo.")]
    [InlineData(HttpStatusCode.Unauthorized, "Não foi possível entrar na demonstração. Tente de novo.")]
    public void O_erro_da_API_aparece_na_tela_e_nenhuma_sessao_e_guardada(HttpStatusCode status, string mensagem)
    {
        ComDemoAtiva();
        Api.Responder = _ => Task.FromResult(ManipuladorFalso.Json(status, new { }));
        var tela = Abrir();

        tela.FindAll(".demo button")[0].Click();

        tela.WaitForAssertion(() => Assert.Equal(mensagem, tela.Find("[role=alert]").TextContent));
        Assert.Empty(Armazenamento.Valores);
        Assert.All(tela.FindAll(".demo button"), b => Assert.False(b.HasAttribute("disabled")));
    }

    [Fact]
    public void Sem_rede_o_erro_de_conexao_aparece()
    {
        ComDemoAtiva();
        Api.Responder = _ => throw new HttpRequestException("sem rede");
        var tela = Abrir();

        tela.FindAll(".demo button")[2].Click();

        tela.WaitForAssertion(() => Assert.Equal("Não foi possível falar com o servidor.", tela.Find("[role=alert]").TextContent));
    }

    [Fact]
    public void Enquanto_o_servidor_nao_esta_pronto_os_botoes_e_o_Entrar_ficam_desabilitados_com_o_aviso()
    {
        ComDemoAtiva();
        SemServidorPronto();
        // O servidor ainda dorme: o /saude/vivo falha.
        Api.Responder = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var tela = Abrir();

        Assert.All(tela.FindAll(".demo button"), b => Assert.True(b.HasAttribute("disabled")));
        var entrar = tela.Find("button[type=submit]");
        Assert.True(entrar.HasAttribute("disabled"));
        Assert.Equal("Aguardando o servidor", entrar.TextContent);
        Assert.Equal("Aguardando o servidor", tela.Find(".demo-aguardando").TextContent);
    }

    [Fact]
    public void Quando_o_servidor_responde_os_botoes_e_o_Entrar_voltam()
    {
        ComDemoAtiva();
        SemServidorPronto();
        var acordou = false;
        Api.Responder = _ => Task.FromResult(new HttpResponseMessage(acordou ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable));
        var tela = Abrir();
        var servidor = Services.GetRequiredService<ServicoDoServidor>();
        servidor.Iniciar();
        tela.WaitForState(() => Api.Pedidos.Count == 1);

        // A próxima tentativa (aos 5 s) encontra a API acordada.
        acordou = true;
        for (var segundo = 1; segundo <= 5; segundo++)
        {
            Relogio.Advance(TimeSpan.FromSeconds(1));
            var esperado = segundo;
            tela.WaitForState(() => servidor.SegundosDeEspera >= esperado || servidor.Pronto);
        }

        tela.WaitForAssertion(() => Assert.False(tela.Find("button[type=submit]").HasAttribute("disabled")));
        Assert.Equal("Entrar", tela.Find("button[type=submit]").TextContent);
        Assert.All(tela.FindAll(".demo button"), b => Assert.False(b.HasAttribute("disabled")));
        Assert.Empty(tela.FindAll(".demo-aguardando"));
    }
}
