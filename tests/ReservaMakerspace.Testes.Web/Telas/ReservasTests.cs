using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web;
using ReservaMakerspace.Web.Pages;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// "Reservas", a tela da Equipe (item 3 do Foco do plano do 1.9, decisão 4). O relógio é uma sexta, 27/11/2026,
/// 17:40 em São Paulo.
/// </summary>
public class ReservasTests : ContextoDaAgenda
{
    private static readonly UsuarioResposta Ana = new(Guid.Parse("00000000-0000-0000-0000-0000000000a1"), "Ana Aluna", "ana@teste.example", Papel.Usuario);
    private static readonly UsuarioResposta Beto = new(Guid.Parse("00000000-0000-0000-0000-0000000000b2"), "Beto Bolsista", "beto@teste.example", Papel.Equipe);

    /// <summary>O que o <c>GET /reservas</c> devolve (a API falsa não filtra: quem confere os filtros é o pedido registrado).</summary>
    private List<ReservaResposta> TodasAsReservas { get; } = [];

    public ReservasTests()
    {
        var catalogo = Api.Responder;
        Api.Responder = pedido =>
        {
            if (pedido.Metodo == HttpMethod.Get && pedido.Caminho == "/reservas")
            {
                return Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, TodasAsReservas));
            }

            if (pedido.Metodo == HttpMethod.Get && pedido.Caminho == "/usuarios")
            {
                return Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, new[] { Ana, Beto }));
            }

            return catalogo(pedido);
        };
    }

    private static ReservaResposta De(
        DateTimeOffset inicio,
        DateTimeOffset fim,
        SituacaoDaReserva situacao = SituacaoDaReserva.Ativa,
        FinalidadeDaReserva finalidade = FinalidadeDaReserva.ProjetoPessoal,
        string operador = "Ana Aluna",
        string maquina = "Impressora FDM 1",
        string? solicitante = null,
        string? descricao = null,
        string? motivo = null,
        string? canceladaPor = null) =>
        new(
            Guid.NewGuid(), Fdm1, maquina, "Impressora FDM", Guid.NewGuid(), operador, inicio, fim, finalidade,
            solicitante, descricao, situacao, AgoraInicial.AddDays(-3),
            situacao == SituacaoDaReserva.Ativa ? null : AgoraInicial.AddDays(-1), canceladaPor, motivo);

    private IRenderedComponent<Reservas> Abrir(string consulta = "", Papel papel = Papel.Equipe)
    {
        ComSessao(NovaResposta(papel, nome: "Beto Bolsista"));
        Navegacao.NavigateTo("/reservas" + consulta);
        var tela = Render<Reservas>();
        tela.WaitForState(() => tela.FindAll(".abas").Count > 0 || tela.FindAll("[role=alert]").Count > 0);
        return tela;
    }

    private PedidoRegistrado[] PedidosDeReservas() =>
        [.. Api.Pedidos.Where(p => p.Metodo == HttpMethod.Get && p.Caminho == "/reservas")];

    private static List<string> Itens(IRenderedComponent<Reservas> tela) =>
        tela.FindAll(".item").Select(i => i.TextContent).ToList();

    private static void IrParaHistorico(IRenderedComponent<Reservas> tela) =>
        tela.FindAll(".aba").First(a => a.TextContent.StartsWith("Histórico", StringComparison.Ordinal)).Click();

    [Fact]
    public void Sem_filtro_pede_todas_as_reservas_com_o_token_e_sem_consulta()
    {
        var tela = Abrir();

        var pedido = Assert.Single(PedidosDeReservas());
        Assert.Equal("", pedido.Consulta);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        Assert.Equal("Reservas", tela.Find("h1").TextContent);
        Assert.Equal("Todas as máquinas", tela.Find("#maquina option[selected]").TextContent);
        Assert.False(tela.Find("#pessoa").HasAttribute("readonly"));
    }

    [Fact]
    public void Os_filtros_da_URL_vao_na_consulta_da_API()
    {
        Abrir($"?maquina={Fdm2}&pessoa={Ana.Id}");

        var pedido = Assert.Single(PedidosDeReservas());
        Assert.Equal($"?equipamentoId={Fdm2}&usuarioId={Ana.Id}", pedido.Consulta);
    }

    [Fact]
    public void So_o_filtro_escolhido_vai_na_consulta()
    {
        Abrir($"?maquina={Fdm2}");
        Abrir($"?pessoa={Ana.Id}");

        var pedidos = PedidosDeReservas();
        Assert.Equal($"?equipamentoId={Fdm2}", pedidos[0].Consulta);
        Assert.Equal($"?usuarioId={Ana.Id}", pedidos[1].Consulta);
    }

    [Fact]
    public void Os_filtros_da_URL_aparecem_escolhidos()
    {
        var tela = Abrir($"?maquina={Fdm2}&pessoa={Ana.Id}");

        Assert.Equal("Impressora FDM 2", tela.Find("#maquina option[selected]").TextContent);
        Assert.Equal("Impressora FDM", tela.Find("#tipo option[selected]").TextContent);
        tela.WaitForAssertion(() => Assert.Equal("Ana Aluna (ana@teste.example)", tela.Find("#pessoa").GetAttribute("value")));
    }

    [Fact]
    public void Escolher_a_maquina_poe_na_URL_e_pede_de_novo_com_o_filtro()
    {
        var tela = Abrir();

        tela.Find("#maquina").Change(Fdm2.ToString());

        tela.WaitForAssertion(() => Assert.Equal($"/reservas?maquina={Fdm2}", Caminho));
        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeReservas().Length));
        Assert.Equal($"?equipamentoId={Fdm2}", PedidosDeReservas()[1].Consulta);
    }

    [Fact]
    public void Voltar_a_Todas_as_maquinas_tira_o_filtro_da_URL_e_da_consulta()
    {
        var tela = Abrir($"?maquina={Fdm2}&pessoa={Ana.Id}");

        tela.Find("#maquina").Change("");

        tela.WaitForAssertion(() => Assert.Equal($"/reservas?pessoa={Ana.Id}", Caminho));
        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeReservas().Length));
        Assert.Equal($"?usuarioId={Ana.Id}", PedidosDeReservas()[1].Consulta);
    }

    [Fact]
    public void Escolher_a_pessoa_poe_na_URL_e_Todas_as_pessoas_tira()
    {
        var tela = Abrir($"?maquina={Fdm1}");
        tela.WaitForElement("#pessoa");

        tela.Find("#pessoa").Input("beto");
        tela.Find(".resultados .pessoa").Click();

        tela.WaitForAssertion(() => Assert.Equal($"/reservas?maquina={Fdm1}&pessoa={Beto.Id}", Caminho));
        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeReservas().Length));
        Assert.Equal($"?equipamentoId={Fdm1}&usuarioId={Beto.Id}", PedidosDeReservas()[1].Consulta);

        Assert.Equal("Todas as pessoas", tela.Find(".escolhida .botao").TextContent);
        tela.Find(".escolhida .botao").Click();

        tela.WaitForAssertion(() => Assert.Equal($"/reservas?maquina={Fdm1}", Caminho));
        tela.WaitForAssertion(() => Assert.Equal(3, PedidosDeReservas().Length));
        Assert.Equal($"?equipamentoId={Fdm1}", PedidosDeReservas()[2].Consulta);
    }

    [Fact]
    public void Com_os_filtros_tirados_a_URL_volta_a_ser_so_reservas()
    {
        var tela = Abrir($"?maquina={Fdm2}");

        tela.Find("#maquina").Change("");

        tela.WaitForAssertion(() => Assert.Equal("/reservas", Caminho));
    }

    [Fact]
    public void As_abas_tem_contador_e_separam_pelo_fim_e_pela_situacao()
    {
        TodasAsReservas.Add(De(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));
        TodasAsReservas.Add(De(Sp(2026, 11, 26, 9), Sp(2026, 11, 26, 11)));
        TodasAsReservas.Add(De(Sp(2026, 11, 29, 9), Sp(2026, 11, 29, 11), SituacaoDaReserva.CanceladaPeloDono));
        TodasAsReservas.Add(De(Sp(2026, 11, 30, 9), Sp(2026, 11, 30, 11)));

        var tela = Abrir();

        var abas = tela.FindAll(".aba");
        Assert.Equal(["Próximas (2)", "Histórico (2)"], abas.Select(a => a.TextContent));
        Assert.All(abas, a => Assert.Equal("button", a.TagName.ToLowerInvariant()));
        Assert.Equal("true", abas[0].GetAttribute("aria-pressed"));
        Assert.Equal(2, Itens(tela).Count);
    }

    [Fact]
    public void Proximas_em_ordem_de_inicio_e_historico_da_mais_recente_para_a_mais_antiga()
    {
        TodasAsReservas.Add(De(Sp(2026, 12, 2, 9), Sp(2026, 12, 2, 11)));
        TodasAsReservas.Add(De(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 11)));
        TodasAsReservas.Add(De(Sp(2026, 11, 30, 9), Sp(2026, 11, 30, 11)));
        TodasAsReservas.Add(De(Sp(2026, 11, 20, 9), Sp(2026, 11, 20, 11)));
        TodasAsReservas.Add(De(Sp(2026, 11, 25, 9), Sp(2026, 11, 25, 11)));
        TodasAsReservas.Add(De(Sp(2026, 11, 22, 9), Sp(2026, 11, 22, 11), SituacaoDaReserva.CanceladaPelaEquipe));

        var tela = Abrir();

        var proximas = Itens(tela);
        Assert.Contains("Sáb 28/11", proximas[0]);
        Assert.Contains("Seg 30/11", proximas[1]);
        Assert.Contains("Qua 2/12", proximas[2]);
        IrParaHistorico(tela);
        var historico = Itens(tela);
        Assert.Contains("Qua 25/11", historico[0]);
        Assert.Contains("Dom 22/11", historico[1]);
        Assert.Contains("Sex 20/11", historico[2]);
        Assert.Equal("true", tela.FindAll(".aba")[1].GetAttribute("aria-pressed"));
    }

    [Fact]
    public void A_borda_o_fim_igual_ao_agora_vai_para_o_historico_e_um_minuto_depois_ainda_e_proxima()
    {
        // O agora é 17:40.
        TodasAsReservas.Add(De(Sp(2026, 11, 27, 14, 40), Sp(2026, 11, 27, 17, 40)));
        TodasAsReservas.Add(De(Sp(2026, 11, 27, 14, 41), Sp(2026, 11, 27, 17, 41)));

        var tela = Abrir();

        Assert.Equal(["Próximas (1)", "Histórico (1)"], tela.FindAll(".aba").Select(a => a.TextContent));
        var proximas = Itens(tela);
        Assert.Contains("14:41–17:41", Assert.Single(proximas));
        Assert.Contains("Em andamento", proximas[0]);
        IrParaHistorico(tela);
        var historico = Itens(tela);
        Assert.Contains("14:40–17:40", Assert.Single(historico));
        Assert.Contains("Concluída", historico[0]);
    }

    [Fact]
    public void Mostra_o_operador_o_solicitante_a_descricao_e_a_maquina()
    {
        TodasAsReservas.Add(De(
            Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), operador: "Ana Aluna", maquina: "Impressora FDM 2",
            descricao: "Suporte da câmera"));
        TodasAsReservas.Add(De(
            Sp(2026, 11, 29, 9), Sp(2026, 11, 29, 13), finalidade: FinalidadeDaReserva.DemandaDoParque,
            operador: "Beto Bolsista", solicitante: "Prof. Dias"));

        var tela = Abrir();

        var itens = Itens(tela);
        Assert.Contains("Operador: Ana Aluna", itens[0]);
        Assert.Contains("Impressora FDM 2 · Projeto pessoal", itens[0]);
        Assert.Contains("Suporte da câmera", itens[0]);
        Assert.Contains("Operador: Beto Bolsista", itens[1]);
        Assert.Contains("Demanda do parque (para Prof. Dias)", itens[1]);
    }

    [Fact]
    public void A_equipe_ve_cancelada_pelo_dono_e_o_motivo_e_o_autor_dos_outros_cancelamentos()
    {
        TodasAsReservas.Add(De(Sp(2026, 11, 20, 10), Sp(2026, 11, 20, 12), SituacaoDaReserva.CanceladaPeloDono, canceladaPor: "Ana Aluna"));
        TodasAsReservas.Add(De(
            Sp(2026, 11, 22, 10), Sp(2026, 11, 22, 12), SituacaoDaReserva.CanceladaPelaEquipe,
            motivo: "Demanda urgente do parque", canceladaPor: "Beto Bolsista"));
        TodasAsReservas.Add(De(
            Sp(2026, 11, 21, 10), Sp(2026, 11, 21, 12), SituacaoDaReserva.CanceladaPorManutencao, motivo: "Troca do bico"));

        var tela = Abrir();
        IrParaHistorico(tela);

        var historico = Itens(tela);
        var dono = historico.Single(i => i.Contains("Sex 20/11"));
        Assert.Contains("Cancelada pelo dono", dono);
        Assert.DoesNotContain("por você", dono);
        Assert.DoesNotContain("“", dono);
        var equipe = historico.Single(i => i.Contains("Dom 22/11"));
        Assert.Contains("Cancelada pela Equipe", equipe);
        Assert.Contains("“Demanda urgente do parque”", equipe);
        Assert.Contains("por Beto Bolsista", equipe);
        var manutencao = historico.Single(i => i.Contains("Sáb 21/11"));
        Assert.Contains("Cancelada por manutenção", manutencao);
        Assert.Contains("“Troca do bico”", manutencao);
    }

    [Fact]
    public void Nenhum_item_tem_botao_de_cancelar_nem_a_ativa_futura()
    {
        TodasAsReservas.Add(De(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));
        TodasAsReservas.Add(De(Sp(2026, 11, 27, 15), Sp(2026, 11, 27, 19)));

        var tela = Abrir();

        Assert.Equal(2, tela.FindAll(".item").Count);
        Assert.Empty(tela.FindAll(".item button"));
        Assert.DoesNotContain("Cancelar", tela.Markup.Replace("Cancelada", ""));
    }

    [Fact]
    public void Sem_reservas_mostra_o_aviso_de_cada_aba()
    {
        var tela = Abrir();

        Assert.Equal("Nenhuma reserva próxima.", tela.Find(".vazio").TextContent);
        IrParaHistorico(tela);
        Assert.Equal("Nenhuma reserva no histórico.", tela.Find(".vazio").TextContent);
        Assert.Equal(["Próximas (0)", "Histórico (0)"], tela.FindAll(".aba").Select(a => a.TextContent));
    }

    [Fact]
    public void Enquanto_carrega_mostra_o_aviso_de_carregando()
    {
        ComSessao(NovaResposta(Papel.Equipe));
        var liberar = new TaskCompletionSource<HttpResponseMessage>();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Caminho == "/reservas" ? liberar.Task : anterior(pedido);
        Navegacao.NavigateTo("/reservas");

        var tela = Render<Reservas>();

        Assert.Equal("Carregando…", tela.Find(".carregando").TextContent);
        liberar.SetResult(ManipuladorFalso.Json(HttpStatusCode.OK, new List<ReservaResposta>()));
        tela.WaitForElement(".abas");
    }

    [Fact]
    public void O_erro_da_API_mostra_o_detail_e_Tentar_de_novo_pede_outra_vez()
    {
        ComSessao(NovaResposta(Papel.Equipe));
        var falhar = true;
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Caminho == "/reservas" && falhar
            ? Task.FromResult(Problema(HttpStatusCode.Forbidden, "Você não tem acesso a esta lista."))
            : anterior(pedido);
        Navegacao.NavigateTo("/reservas");

        var tela = Render<Reservas>();

        tela.WaitForAssertion(() => Assert.Equal("Você não tem acesso a esta lista.", tela.Find("[role=alert]").TextContent));
        falhar = false;
        tela.Find("[role=alert] + .botao").Click();
        tela.WaitForElement(".abas");
        Assert.Equal(2, PedidosDeReservas().Length);
    }

    [Fact]
    public void Sem_conexao_mostra_a_mensagem_do_servidor()
    {
        ComSessao(NovaResposta(Papel.Equipe));
        Api.Responder = _ => throw new HttpRequestException("sem rede");
        Navegacao.NavigateTo("/reservas");

        var tela = Render<Reservas>();

        tela.WaitForAssertion(() => Assert.Contains("Não foi possível falar com o servidor.", tela.Markup));
        Assert.Empty(tela.FindAll(".abas"));
    }

    // O app inteiro: o roteador, o papel da página e o NotAuthorized (item 1 do Foco).
    private IRenderedComponent<App> AbrirApp(string caminho)
    {
        Navegacao.NavigateTo(caminho);
        return Render<App>();
    }

    [Fact]
    public void O_usuario_que_digita_reservas_ve_o_aviso_sem_ir_ao_login_e_sem_pedido_a_API()
    {
        ComSessao(NovaResposta(Papel.Usuario));

        var app = AbrirApp("/reservas");

        app.WaitForAssertion(() => Assert.Contains("Esta página não é do seu papel.", app.Markup));
        Assert.Equal("/reservas", Caminho);
        Assert.Equal("agenda", app.Find("main a").GetAttribute("href"));
        Assert.Empty(app.FindAll(".abas"));
        Assert.Empty(Api.Pedidos);
        Assert.Equal(["Início", "Agenda", "Minhas reservas"], app.FindAll(".nav a").Select(a => a.TextContent));
    }

    [Theory]
    [InlineData(Papel.Equipe)]
    [InlineData(Papel.Coordenacao)]
    public void A_equipe_e_a_coordenacao_abrem_a_pagina(Papel papel)
    {
        ComSessao(NovaResposta(papel));

        var app = AbrirApp("/reservas");

        app.WaitForAssertion(() => Assert.Equal("Reservas", app.Find("h1").TextContent));
        Assert.DoesNotContain("Esta página não é do seu papel.", app.Markup);
        Assert.Equal("/reservas", Caminho);
    }

    [Fact]
    public void Sem_sessao_a_pagina_leva_ao_login()
    {
        var app = AbrirApp("/reservas?maquina=" + Fdm1);

        app.WaitForAssertion(() => Assert.Equal("/login", Caminho));
        Assert.DoesNotContain("Esta página não é do seu papel.", app.Markup);
        Assert.Empty(Api.Pedidos);
    }


    [Fact]
    public async Task Quando_a_sessao_ganha_o_papel_a_pagina_deixa_de_mostrar_o_aviso_e_abre()
    {
        // O papel mudou e a sessão foi atualizada: o NotAuthorized sai e a página abre, sem recarregar.
        ComSessao(NovaResposta(Papel.Usuario));
        var app = AbrirApp("/reservas");
        app.WaitForAssertion(() => Assert.Contains("Esta página não é do seu papel.", app.Markup));
        var sessao = Services.GetRequiredService<ServicoDeSessao>();
        var atual = (await sessao.ObterAsync())!.Usuario;

        await sessao.AtualizarUsuarioAsync(atual with { Papel = Papel.Equipe });

        app.WaitForAssertion(() => Assert.Equal("Reservas", app.Find("h1").TextContent));
        Assert.DoesNotContain("Esta página não é do seu papel.", app.Markup);
    }
}
