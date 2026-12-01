using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Layout;
using ReservaMakerspace.Web.Servidor;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>
/// A faixa "Acordando o servidor" e o serviço que a alimenta (plano do 1.11, decisão 14). O relógio é o falso: o teste
/// avança um segundo por vez e espera o serviço contar o segundo antes de seguir.
/// </summary>
public class FaixaDoServidorTests : ContextoDoWeb
{
    private bool _acordou;

    public FaixaDoServidorTests()
    {
        SemServidorPronto();
        // O servidor dormindo responde 503 (o proxy do Render, enquanto a API sobe); acordado, 200.
        Api.Responder = pedido => Task.FromResult(
            new HttpResponseMessage(pedido.Caminho == "/saude/vivo" && _acordou ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable));
    }

    private ServicoDoServidor Servidor => Services.GetRequiredService<ServicoDoServidor>();

    private IRenderedComponent<FaixaDoServidor> Abrir()
    {
        var faixa = Render<FaixaDoServidor>();
        faixa.WaitForState(() => Api.Pedidos.Count == 1);
        return faixa;
    }

    /// <summary>Avança o relógio falso um segundo por vez, esperando o serviço contar cada um.</summary>
    private void Avancar<T>(IRenderedComponent<T> componente, int segundos)
        where T : IComponent
    {
        for (var i = 0; i < segundos; i++)
        {
            var esperado = Servidor.SegundosDeEspera + 1;
            Relogio.Advance(TimeSpan.FromSeconds(1));
            componente.WaitForState(() =>
                Servidor.SegundosDeEspera >= esperado || Servidor.Pronto || Servidor.Situacao == SituacaoDoServidor.SemResposta);
        }
    }

    [Fact]
    public void Nos_primeiros_3_segundos_a_faixa_nao_aparece_e_a_API_ja_foi_perguntada_uma_vez()
    {
        var faixa = Abrir();

        Avancar(faixa, 2);

        Assert.Empty(faixa.FindAll(".faixa-servidor"));
        Assert.Equal(SituacaoDoServidor.Verificando, Servidor.Situacao);
        var pedido = Assert.Single(Api.Pedidos);
        Assert.Equal(HttpMethod.Get, pedido.Metodo);
        Assert.Equal("/saude/vivo", pedido.Caminho);
    }

    [Fact]
    public void Aos_3_segundos_a_faixa_aparece_e_conta_os_segundos()
    {
        var faixa = Abrir();

        Avancar(faixa, 3);

        faixa.WaitForAssertion(() => Assert.Equal(
            "Acordando o servidor gratuito… pode levar até 2 minutos (3 s)",
            faixa.Find(".faixa-servidor").TextContent.Trim()));
        Assert.Equal("status", faixa.Find(".faixa-servidor").GetAttribute("role"));

        Avancar(faixa, 7);

        faixa.WaitForAssertion(() => Assert.Contains("(10 s)", faixa.Find(".faixa-servidor").TextContent));
    }

    [Fact]
    public void Tenta_de_novo_a_cada_5_segundos()
    {
        var faixa = Abrir();

        Avancar(faixa, 10);

        // Aos 0, 5 e 10 s.
        Assert.Equal(3, Api.Pedidos.Count);
        Assert.All(Api.Pedidos, p => Assert.Equal("/saude/vivo", p.Caminho));
    }

    [Fact]
    public void Quando_a_API_responde_a_faixa_some_e_o_app_para_de_perguntar()
    {
        var faixa = Abrir();
        Avancar(faixa, 4);
        faixa.WaitForElement(".faixa-servidor");

        _acordou = true;
        // A próxima tentativa é aos 5 s.
        Avancar(faixa, 1);

        faixa.WaitForAssertion(() => Assert.Empty(faixa.FindAll(".faixa-servidor")));
        Assert.True(Servidor.Pronto);

        var pedidos = Api.Pedidos.Count;
        Relogio.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(pedidos, Api.Pedidos.Count);
    }

    [Fact]
    public void Se_a_API_responde_logo_a_faixa_nunca_aparece()
    {
        _acordou = true;

        var faixa = Render<FaixaDoServidor>();

        faixa.WaitForAssertion(() => Assert.True(Servidor.Pronto));
        Assert.Empty(faixa.FindAll(".faixa-servidor"));
    }

    [Fact]
    public void Depois_de_3_minutos_sem_resposta_o_app_desiste_e_pede_para_recarregar()
    {
        var faixa = Abrir();

        Avancar(faixa, 180);

        faixa.WaitForAssertion(() => Assert.Equal(SituacaoDoServidor.SemResposta, Servidor.Situacao));
        var aviso = faixa.Find(".faixa-servidor");
        Assert.Equal("alert", aviso.GetAttribute("role"));
        Assert.Contains("O servidor não respondeu.", aviso.TextContent);
        Assert.Contains("Recarregue a página", aviso.TextContent);
        Assert.DoesNotContain("Acordando", faixa.Markup);

        // Tentativas aos 0, 5, ..., 175 s: 36 no total, e nenhuma depois de desistir.
        Assert.Equal(36, Api.Pedidos.Count);
        Relogio.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(36, Api.Pedidos.Count);
    }

    [Fact]
    public void Os_dois_layouts_tem_a_faixa()
    {
        var layoutDoLogin = Render<LayoutDoLogin>(p => p.Add(l => l.Body, (RenderFragment)(_ => { })));
        layoutDoLogin.WaitForState(() => Api.Pedidos.Count == 1);
        Avancar(layoutDoLogin, 3);
        layoutDoLogin.WaitForAssertion(() => Assert.Single(layoutDoLogin.FindAll(".faixa-servidor")));

        // O serviço é um só no app inteiro: o segundo layout já o encontra acordando.
        var principal = Render<MainLayout>(p => p.Add(l => l.Body, "<p>Corpo</p>"));
        principal.WaitForAssertion(() => Assert.Single(principal.FindAll(".faixa-servidor")));
    }
}
