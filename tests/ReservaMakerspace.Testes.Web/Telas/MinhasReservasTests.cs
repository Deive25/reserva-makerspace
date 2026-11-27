using System.Net;
using Bunit;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Componentes;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// "Minhas reservas" e o cancelamento (item 6 do Foco do plano do 1.8, decisões 9 e 10). O relógio é uma sexta,
/// 27/11/2026, 17:40 em São Paulo.
/// </summary>
public class MinhasReservasTests : ContextoDaAgenda
{
    private static ReservaResposta Dela(
        DateTimeOffset inicio,
        DateTimeOffset fim,
        SituacaoDaReserva situacao = SituacaoDaReserva.Ativa,
        FinalidadeDaReserva finalidade = FinalidadeDaReserva.ProjetoPessoal,
        string maquina = "Impressora FDM 1",
        string? motivo = null,
        string? canceladaPor = null,
        string? solicitante = null,
        Guid? id = null) =>
        new(
            id ?? Guid.NewGuid(), Fdm1, maquina, "Impressora FDM", Guid.NewGuid(), "Ana Aluna", inicio, fim, finalidade,
            solicitante, null, situacao, AgoraInicial.AddDays(-3),
            situacao == SituacaoDaReserva.Ativa ? null : AgoraInicial.AddDays(-1), canceladaPor, motivo);

    private IRenderedComponent<MinhasReservas> Abrir()
    {
        ComSessao();
        var tela = Render<MinhasReservas>();
        tela.WaitForState(() => tela.FindAll(".abas").Count > 0 || tela.FindAll("[role=alert]").Count > 0);
        return tela;
    }

    private static List<string> Itens(IRenderedComponent<MinhasReservas> tela) =>
        tela.FindAll(".item").Select(i => i.TextContent).ToList();

    private static void IrParaHistorico(IRenderedComponent<MinhasReservas> tela) =>
        tela.FindAll(".aba").First(a => a.TextContent == "Histórico").Click();

    [Fact]
    public void Pede_as_reservas_da_pessoa_com_o_token_e_tem_as_duas_abas_como_botoes()
    {
        var tela = Abrir();

        var pedido = Assert.Single(Api.Pedidos);
        Assert.Equal(HttpMethod.Get, pedido.Metodo);
        Assert.Equal("/me/reservas", pedido.Caminho);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        var abas = tela.FindAll(".aba");
        Assert.Equal(["Próximas", "Histórico"], abas.Select(a => a.TextContent));
        Assert.All(abas, a => Assert.Equal("button", a.TagName.ToLowerInvariant()));
        Assert.Equal("true", abas[0].GetAttribute("aria-pressed"));
        Assert.Equal("false", abas[1].GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Separa_as_abas_pelo_fim_e_pela_situacao()
    {
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 26, 9), Sp(2026, 11, 26, 11)));
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 29, 9), Sp(2026, 11, 29, 11), SituacaoDaReserva.CanceladaPeloDono));

        var tela = Abrir();

        var proximas = Itens(tela);
        Assert.Single(proximas);
        Assert.Contains("Sáb 28/11, 09:00–13:00", proximas[0]);
        IrParaHistorico(tela);
        var historico = Itens(tela);
        Assert.Equal(2, historico.Count);
        Assert.Contains("Dom 29/11", historico[0]);
        Assert.Contains("Qui 26/11", historico[1]);
        Assert.Equal("true", tela.FindAll(".aba")[1].GetAttribute("aria-pressed"));
    }

    [Fact]
    public void A_borda_o_fim_igual_ao_agora_vai_para_o_historico_e_um_minuto_depois_ainda_e_proxima()
    {
        // O agora é 17:40.
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 14, 40), Sp(2026, 11, 27, 17, 40)));
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 14, 41), Sp(2026, 11, 27, 17, 41)));

        var tela = Abrir();

        var proximas = Itens(tela);
        Assert.Single(proximas);
        Assert.Contains("14:41–17:41", proximas[0]);
        Assert.Contains("Em andamento", proximas[0]);
        IrParaHistorico(tela);
        var historico = Itens(tela);
        Assert.Single(historico);
        Assert.Contains("14:40–17:40", historico[0]);
        Assert.Contains("Concluída", historico[0]);
        Assert.DoesNotContain("Cancelar", historico[0]);
    }

    [Fact]
    public void Mostra_a_situacao_de_cada_reserva_com_o_motivo_e_quem_cancelou()
    {
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 15), Sp(2026, 11, 27, 19)));
        ReservasDaPessoa.Add(Dela(
            Sp(2026, 11, 22, 10), Sp(2026, 11, 22, 12), SituacaoDaReserva.CanceladaPelaEquipe,
            motivo: "Demanda urgente do parque", canceladaPor: "Beto Bolsista"));
        ReservasDaPessoa.Add(Dela(
            Sp(2026, 11, 21, 10), Sp(2026, 11, 21, 12), SituacaoDaReserva.CanceladaPorManutencao,
            motivo: "Troca do bico"));
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 20, 10), Sp(2026, 11, 20, 12), SituacaoDaReserva.CanceladaPeloDono, canceladaPor: "Ana Aluna"));

        var tela = Abrir();

        var proximas = Itens(tela);
        Assert.Contains("Ativa", proximas.Single(i => i.Contains("Sáb 28/11")));
        Assert.Contains("Em andamento", proximas.Single(i => i.Contains("Sex 27/11")));
        IrParaHistorico(tela);
        var historico = Itens(tela);
        var equipe = historico.Single(i => i.Contains("Dom 22/11"));
        Assert.Contains("Cancelada pela Equipe", equipe);
        Assert.Contains("“Demanda urgente do parque”", equipe);
        Assert.Contains("por Beto Bolsista", equipe);
        var manutencao = historico.Single(i => i.Contains("Sáb 21/11"));
        Assert.Contains("Cancelada por manutenção", manutencao);
        Assert.Contains("“Troca do bico”", manutencao);
        var dono = historico.Single(i => i.Contains("Sex 20/11"));
        Assert.Contains("Cancelada por você", dono);
        Assert.DoesNotContain("Ana Aluna", dono);
    }

    [Fact]
    public void Cada_item_mostra_a_maquina_e_a_finalidade()
    {
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), maquina: "Impressora FDM 2"));
        ReservasDaPessoa.Add(Dela(
            Sp(2026, 11, 29, 9), Sp(2026, 11, 29, 13), finalidade: FinalidadeDaReserva.DemandaDoParque, solicitante: "Prof. Dias"));

        var tela = Abrir();

        var itens = Itens(tela);
        Assert.Contains("Impressora FDM 2 · Projeto pessoal", itens[0]);
        Assert.Contains("Impressora FDM 1 · Demanda do parque (para Prof. Dias)", itens[1]);
    }

    [Theory]
    [InlineData(0, "0 ativas de 2 pessoais")]
    [InlineData(1, "1 ativa de 2 pessoais")]
    [InlineData(2, "2 ativas de 2 pessoais")]
    public void O_topo_conta_as_pessoais_ativas_que_ainda_nao_acabaram(int quantas, string esperado)
    {
        for (var i = 0; i < quantas; i++)
        {
            ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28 + i, 9), Sp(2026, 11, 28 + i, 13)));
        }

        // Não contam: demanda do parque, cancelada e a que já acabou.
        ReservasDaPessoa.Add(Dela(Sp(2026, 12, 1, 9), Sp(2026, 12, 1, 13), finalidade: FinalidadeDaReserva.DemandaDoParque));
        ReservasDaPessoa.Add(Dela(Sp(2026, 12, 2, 9), Sp(2026, 12, 2, 13), SituacaoDaReserva.CanceladaPeloDono));
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 20, 9), Sp(2026, 11, 20, 13)));

        var tela = Abrir();

        Assert.Equal(esperado, tela.Find(".resumo").TextContent);
    }

    [Fact]
    public void A_pessoal_em_andamento_conta_no_topo()
    {
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 15), Sp(2026, 11, 27, 19)));

        var tela = Abrir();

        Assert.Equal("1 ativa de 2 pessoais", tela.Find(".resumo").TextContent);
    }

    [Fact]
    public void Cancelar_so_aparece_na_ativa_que_ainda_nao_comecou()
    {
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));       // futura
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 15), Sp(2026, 11, 27, 19)));      // em andamento
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 17, 40), Sp(2026, 11, 27, 19)));  // começa exatamente agora

        var tela = Abrir();

        var itens = tela.FindAll(".item");
        Assert.Equal(3, itens.Count);
        Assert.Contains("Sáb 28/11", itens[2].TextContent);
        var comBotao = itens.Where(i => i.QuerySelector(".botao") is not null).ToList();
        Assert.Single(comBotao);
        Assert.Contains("Sáb 28/11", comBotao[0].TextContent);
        Assert.Equal("Cancelar", comBotao[0].QuerySelector(".botao")!.TextContent);
        Assert.Equal("button", comBotao[0].QuerySelector(".botao")!.TagName.ToLowerInvariant());
    }

    [Fact]
    public void Cancelar_pede_a_confirmacao_na_propria_tela_e_Voltar_desiste()
    {
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));
        var tela = Abrir();

        tela.Find(".item .botao").Click();

        Assert.Equal("Cancelar a reserva de Sáb 28/11, 09:00–13:00?", tela.Find(".confirmacao p").TextContent);
        Assert.Equal(["Sim, cancelar", "Voltar"], tela.FindAll(".confirmacao .botao").Select(b => b.TextContent));
        tela.FindAll(".confirmacao .botao").First(b => b.TextContent == "Voltar").Click();
        Assert.Empty(tela.FindAll(".confirmacao"));
        Assert.Equal("Cancelar", tela.Find(".item .botao").TextContent);
        Assert.Single(Api.Pedidos);
    }

    [Fact]
    public void Sim_cancelar_manda_o_POST_do_cancelamento_e_recarrega_a_lista()
    {
        var id = Guid.NewGuid();
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), id: id));
        RespostaDoCancelamento = _ =>
        {
            ReservasDaPessoa.Clear();
            ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), SituacaoDaReserva.CanceladaPeloDono, id: id));
            return ManipuladorFalso.Json(HttpStatusCode.OK, new { });
        };
        var tela = Abrir();
        tela.Find(".item .botao").Click();

        tela.FindAll(".confirmacao .botao").First(b => b.TextContent == "Sim, cancelar").Click();

        tela.WaitForAssertion(() => Assert.Equal("Reserva cancelada.", tela.Find(".alerta-aviso").TextContent));
        var pedido = Assert.Single(Api.Pedidos, p => p.Metodo == HttpMethod.Post);
        Assert.Equal($"/reservas/{id}/cancelamento", pedido.Caminho);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        Assert.Equal(2, Api.Pedidos.Count(p => p.Caminho == "/me/reservas"));
        Assert.Empty(tela.FindAll(".item"));
        Assert.Equal("0 ativas de 2 pessoais", tela.Find(".resumo").TextContent);
        IrParaHistorico(tela);
        Assert.Contains("Cancelada por você", Itens(tela)[0]);
    }

    [Fact]
    public void O_409_do_cancelamento_mostra_o_detail_e_recarrega_a_lista()
    {
        var id = Guid.NewGuid();
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), id: id));
        RespostaDoCancelamento = _ =>
        {
            // A reserva começou enquanto a tela estava aberta.
            ReservasDaPessoa.Clear();
            ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 17), Sp(2026, 11, 27, 19), id: id));
            return Problema(HttpStatusCode.Conflict, "A reserva já começou.");
        };
        var tela = Abrir();
        tela.Find(".item .botao").Click();

        tela.FindAll(".confirmacao .botao").First(b => b.TextContent == "Sim, cancelar").Click();

        tela.WaitForAssertion(() => Assert.Equal("A reserva já começou.", tela.Find(".alerta-aviso").TextContent));
        Assert.Equal(2, Api.Pedidos.Count(p => p.Caminho == "/me/reservas"));
        var item = Assert.Single(tela.FindAll(".item"));
        Assert.Contains("Em andamento", item.TextContent);
        Assert.Empty(item.QuerySelectorAll(".botao"));
    }

    [Fact]
    public void Enquanto_o_cancelamento_esta_no_ar_os_botoes_ficam_desligados()
    {
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));
        var liberar = new TaskCompletionSource<HttpResponseMessage>();
        var tela = Abrir();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post ? liberar.Task : anterior(pedido);
        tela.Find(".item .botao").Click();

        tela.FindAll(".confirmacao .botao").First(b => b.TextContent == "Sim, cancelar").Click();

        tela.WaitForAssertion(() => Assert.All(tela.FindAll(".confirmacao .botao"), b => Assert.True(b.HasAttribute("disabled"))));
        liberar.SetResult(ManipuladorFalso.Json(HttpStatusCode.OK, new { }));
        tela.WaitForAssertion(() => Assert.Equal("Reserva cancelada.", tela.Find(".alerta-aviso").TextContent));
    }

    [Fact]
    public void Sem_reservas_mostra_o_aviso_de_cada_aba()
    {
        var tela = Abrir();

        Assert.Equal("Nenhuma reserva próxima.", tela.Find(".vazio").TextContent);
        IrParaHistorico(tela);
        Assert.Equal("Nenhuma reserva no histórico.", tela.Find(".vazio").TextContent);
        Assert.Equal("0 ativas de 2 pessoais", tela.Find(".resumo").TextContent);
    }

    [Fact]
    public void Falha_de_rede_ao_carregar_mostra_a_mensagem()
    {
        ComSessao();
        Api.Responder = _ => throw new HttpRequestException("sem rede");

        var tela = Render<MinhasReservas>();

        tela.WaitForAssertion(() => Assert.Equal("Não foi possível falar com o servidor.", tela.Find("[role=alert]").TextContent));
    }

    [Theory]
    [InlineData(SituacaoDaReserva.CanceladaPeloDono)]
    [InlineData(SituacaoDaReserva.CanceladaPelaEquipe)]
    [InlineData(SituacaoDaReserva.CanceladaPorManutencao)]
    public void Uma_reserva_cancelada_com_inicio_no_futuro_nao_mostra_Cancelar(SituacaoDaReserva situacao)
    {
        var reserva = Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), situacao);

        var item = Render<ItemDeReserva>(p => p.Add(i => i.Reserva, reserva).Add(i => i.Agora, AgoraInicial));

        Assert.Empty(item.FindAll("button"));
        Assert.DoesNotContain("Cancelar", item.Find("li").TextContent.Replace("Cancelada", ""));
    }

    [Fact]
    public void A_ativa_com_inicio_no_futuro_mostra_Cancelar_no_item()
    {
        var reserva = Dela(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13));

        var item = Render<ItemDeReserva>(p => p.Add(i => i.Reserva, reserva).Add(i => i.Agora, AgoraInicial));

        Assert.Equal("Cancelar", Assert.Single(item.FindAll("button")).TextContent);
    }

    [Fact]
    public void A_pessoal_que_acaba_exatamente_agora_nao_conta_no_topo_e_um_minuto_depois_conta()
    {
        // O agora é 17:40: fim igual ao agora já acabou.
        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 14, 40), Sp(2026, 11, 27, 17, 40)));

        var tela = Abrir();

        Assert.Equal("0 ativas de 2 pessoais", tela.Find(".resumo").TextContent);

        ReservasDaPessoa.Add(Dela(Sp(2026, 11, 27, 14, 41), Sp(2026, 11, 27, 17, 41)));
        var depois = Abrir();
        Assert.Equal("1 ativa de 2 pessoais", depois.Find(".resumo").TextContent);
    }
}
