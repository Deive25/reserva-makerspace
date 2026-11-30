using System.Net;
using System.Text.Json;
using Bunit;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Contratos.Manutencoes;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// "Manutenções", a tela da Equipe (item 5 do Foco do plano do 1.9, decisão 6). Quem está logado é o Beto (Equipe); o
/// relógio é uma sexta, 27/11/2026, 17:40 em São Paulo (20:40Z).
/// </summary>
public class ManutencoesTests : ContextoDaAgenda
{
    private static readonly UsuarioResposta Beto = new(Guid.Parse("00000000-0000-0000-0000-0000000000b2"), "Beto Bolsista", "beto@teste.example", Papel.Equipe);

    /// <summary>O que o <c>GET /equipamentos/{id}/manutencoes</c> devolve (a API falsa não filtra pela máquina).</summary>
    private List<ManutencaoResposta> DaMaquina { get; } = [];

    private Func<PedidoRegistrado, HttpResponseMessage> RespostaDoRegistro { get; set; } =
        _ => ManipuladorFalso.Json(HttpStatusCode.Created, new { });

    private Func<PedidoRegistrado, HttpResponseMessage> RespostaDoEncerramento { get; set; } =
        _ => ManipuladorFalso.Json(HttpStatusCode.OK, new { });

    public ManutencoesTests()
    {
        var catalogo = Api.Responder;
        Api.Responder = pedido =>
        {
            var caminho = pedido.Caminho;
            if (caminho.StartsWith("/equipamentos/", StringComparison.Ordinal) && caminho.EndsWith("/manutencoes", StringComparison.Ordinal))
            {
                return Task.FromResult(pedido.Metodo == HttpMethod.Get
                    ? ManipuladorFalso.Json(HttpStatusCode.OK, DaMaquina)
                    : RespostaDoRegistro(pedido));
            }

            if (pedido.Metodo == HttpMethod.Post && caminho.EndsWith("/encerramento", StringComparison.Ordinal))
            {
                return Task.FromResult(RespostaDoEncerramento(pedido));
            }

            return catalogo(pedido);
        };
    }

    private static ManutencaoResposta Manutencao(
        DateTimeOffset inicio,
        DateTimeOffset fim,
        string motivo = "Troca do bico",
        SituacaoDaManutencao situacao = SituacaoDaManutencao.Ativa,
        DateTimeOffset? encerradaEm = null,
        string? encerradaPor = null) =>
        new(
            Guid.NewGuid(), Fdm1, "Impressora FDM 1", inicio, fim, motivo, situacao, AgoraInicial.AddDays(-2), "Beto Bolsista",
            encerradaEm, encerradaPor);

    private IRenderedComponent<Manutencoes> Abrir(string consulta = "")
    {
        ComSessao(new RespostaDeLogin("token-de-teste", AgoraInicial.AddMinutes(60), Beto));
        Navegacao.NavigateTo("/manutencoes" + consulta);
        var tela = Render<Manutencoes>();
        tela.WaitForState(() => tela.FindAll(".lista, .vazio").Count > 0 || tela.FindAll("[role=alert]").Count > 0);
        return tela;
    }

    private PedidoRegistrado[] Pedidos(HttpMethod metodo, string caminho) =>
        [.. Api.Pedidos.Where(p => p.Metodo == metodo && p.Caminho == caminho)];

    private PedidoRegistrado[] Listagens() =>
        [.. Api.Pedidos.Where(p => p.Metodo == HttpMethod.Get && p.Caminho.EndsWith("/manutencoes", StringComparison.Ordinal))];

    private PedidoRegistrado[] Registros() =>
        [.. Api.Pedidos.Where(p => p.Metodo == HttpMethod.Post && p.Caminho.EndsWith("/manutencoes", StringComparison.Ordinal))];

    private static List<string> Itens(IRenderedComponent<Manutencoes> tela) =>
        tela.FindAll(".item").Select(i => i.TextContent).ToList();

    private static JsonElement Corpo(PedidoRegistrado pedido) => JsonDocument.Parse(pedido.Corpo!).RootElement;

    private static void Preencher(IRenderedComponent<Manutencoes> tela, string fim = "2026-11-27T19:40", string motivo = "Troca do bico")
    {
        tela.Find("#fim").Change(fim);
        tela.Find("#motivo").Change(motivo);
    }

    // As quatro bordas do relógio (item 5 do Foco). O agora é 17:40 em São Paulo.
    private static readonly DateTimeOffset Agora = AgoraInicial;

    [Fact]
    public void Sem_maquina_na_URL_abre_a_primeira_ativa_sem_as_opcoes_de_todas()
    {
        var tela = Abrir();

        var pedido = Assert.Single(Listagens());
        Assert.Equal($"/equipamentos/{Fdm1}/manutencoes", pedido.Caminho);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        Assert.Equal("Manutenções", tela.Find("h1").TextContent);
        Assert.Equal("Impressora FDM 1", tela.Find("#maquina option[selected]").TextContent);
        Assert.DoesNotContain("Todas as máquinas", tela.Find("#maquina").TextContent);
    }

    [Fact]
    public void A_maquina_da_URL_e_a_pedida()
    {
        var tela = Abrir($"?maquina={Fdm2}");

        Assert.Equal($"/equipamentos/{Fdm2}/manutencoes", Assert.Single(Listagens()).Caminho);
        Assert.Equal("Impressora FDM 2", tela.Find("#maquina option[selected]").TextContent);
    }

    [Fact]
    public void Escolher_a_maquina_poe_na_URL_e_pede_a_lista_dela()
    {
        var tela = Abrir();

        tela.Find("#maquina").Change(Fdm2.ToString());

        tela.WaitForAssertion(() => Assert.Equal($"/manutencoes?maquina={Fdm2}", Caminho));
        tela.WaitForAssertion(() => Assert.Equal(2, Listagens().Length));
        Assert.Equal($"/equipamentos/{Fdm2}/manutencoes", Listagens()[1].Caminho);
    }

    [Fact]
    public void Trocar_o_tipo_abre_a_primeira_maquina_ativa_dele()
    {
        var tela = Abrir();

        tela.Find("#tipo").Change(TipoResina.ToString());

        tela.WaitForAssertion(() => Assert.Equal($"/manutencoes?maquina={Resina}", Caminho));
    }

    [Fact]
    public void Uma_maquina_inativa_pode_ser_aberta_e_aceita_manutencao()
    {
        var tela = Abrir($"?maquina={ScannerInativo}");
        Preencher(tela);

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Registros()));
        Assert.Equal($"/equipamentos/{ScannerInativo}/manutencoes", Registros()[0].Caminho);
        Assert.Contains("(inativa)", tela.Find(".maquina-escolhida").TextContent);
    }

    [Fact]
    public void Sem_manutencoes_diz_que_nao_ha_nenhuma()
    {
        var tela = Abrir();

        Assert.Contains("Nenhuma manutenção registrada para esta máquina.", tela.Markup);
    }

    [Fact]
    public void O_item_mostra_o_periodo_o_motivo_e_quem_registrou()
    {
        DaMaquina.Add(Manutencao(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), motivo: "Troca do bico"));

        var tela = Abrir();

        var item = Assert.Single(Itens(tela));
        Assert.Contains("Sáb 28/11, 09:00–13:00", item);
        Assert.Contains("Troca do bico", item);
        Assert.Contains("Registrada por Beto Bolsista em 25/11/2026 17:40", item);
    }

    [Fact]
    public void A_situacao_de_cada_item_sai_do_relogio_nas_bordas()
    {
        DaMaquina.Add(Manutencao(Agora.AddHours(1), Agora.AddHours(3), motivo: "Prevista comum"));
        DaMaquina.Add(Manutencao(Agora.AddSeconds(1), Agora.AddHours(3), motivo: "Começa um segundo depois"));
        DaMaquina.Add(Manutencao(Agora, Agora.AddHours(1), motivo: "Começa agora"));
        DaMaquina.Add(Manutencao(Agora.AddHours(-1), Agora.AddSeconds(1), motivo: "Acaba um segundo depois"));
        DaMaquina.Add(Manutencao(Agora.AddHours(-1), Agora, motivo: "Acaba agora"));
        DaMaquina.Add(Manutencao(Agora.AddHours(-3), Agora.AddHours(-1), motivo: "Já acabou"));
        DaMaquina.Add(Manutencao(Agora.AddHours(1), Agora.AddHours(2), motivo: "Foi cancelada", situacao: SituacaoDaManutencao.Cancelada));

        var tela = Abrir();

        string Situacao(string motivo) =>
            tela.FindAll(".item").Single(i => i.TextContent.Contains(motivo, StringComparison.Ordinal)).QuerySelector(".chip")!.TextContent;
        Assert.Equal("Prevista", Situacao("Prevista comum"));
        Assert.Equal("Prevista", Situacao("Começa um segundo depois"));
        Assert.Equal("Em andamento", Situacao("Começa agora"));
        Assert.Equal("Em andamento", Situacao("Acaba um segundo depois"));
        Assert.Equal("Encerrada", Situacao("Acaba agora"));
        Assert.Equal("Encerrada", Situacao("Já acabou"));
        Assert.Equal("Cancelada", Situacao("Foi cancelada"));
    }

    [Fact]
    public void O_encerrar_so_aparece_nas_ativas_que_ainda_nao_acabaram()
    {
        DaMaquina.Add(Manutencao(Agora.AddHours(1), Agora.AddHours(3), motivo: "Prevista"));
        DaMaquina.Add(Manutencao(Agora, Agora.AddHours(1), motivo: "Em andamento"));
        DaMaquina.Add(Manutencao(Agora.AddHours(-1), Agora, motivo: "Acaba agora"));
        DaMaquina.Add(Manutencao(Agora.AddHours(-3), Agora.AddHours(-1), motivo: "Já acabou"));
        DaMaquina.Add(Manutencao(Agora.AddHours(1), Agora.AddHours(2), motivo: "Cancelada", situacao: SituacaoDaManutencao.Cancelada));

        var tela = Abrir();

        var comBotao = tela.FindAll(".item").Where(i => i.QuerySelector(".botao") is not null).Select(i => i.TextContent).ToList();
        Assert.Equal(2, comBotao.Count);
        Assert.Contains(comBotao, i => i.Contains("Prevista", StringComparison.Ordinal));
        Assert.Contains(comBotao, i => i.Contains("Em andamento", StringComparison.Ordinal));
    }

    [Fact]
    public void Uma_ativa_encerrada_antes_da_hora_mostra_quem_encerrou_e_quando()
    {
        DaMaquina.Add(Manutencao(
            Agora.AddHours(-2), Agora.AddMinutes(-10), encerradaEm: Agora.AddMinutes(-10), encerradaPor: "Carla Coordenadora"));

        var tela = Abrir();

        var item = Assert.Single(Itens(tela));
        Assert.Contains("Encerrada", item);
        Assert.Contains("Encerrada por Carla Coordenadora em 27/11/2026 17:30", item);
    }

    [Fact]
    public void Encerrar_pede_a_confirmacao_no_proprio_item_e_Voltar_nao_pede_nada()
    {
        DaMaquina.Add(Manutencao(Agora, Agora.AddHours(1)));
        var tela = Abrir();

        tela.Find(".item .botao").Click();

        var grupo = tela.Find(".item [role=group]");
        Assert.Equal("Confirmar o encerramento", grupo.GetAttribute("aria-label"));
        Assert.Contains(
            "Encerrar agora? Em andamento, o fim passa a ser agora; se ainda não começou, ela é cancelada. As reservas canceladas não voltam.",
            grupo.TextContent);

        grupo.QuerySelector(".botao-secundario")!.Click();

        Assert.Empty(tela.FindAll(".item [role=group]"));
        Assert.DoesNotContain(Api.Pedidos, p => p.Metodo == HttpMethod.Post);
    }

    [Fact]
    public void Confirmar_o_encerramento_manda_o_pedido_sem_corpo_e_o_200_recarrega()
    {
        var manutencao = Manutencao(Agora, Agora.AddHours(1));
        DaMaquina.Add(manutencao);
        var tela = Abrir();
        RespostaDoEncerramento = _ =>
        {
            DaMaquina[0] = manutencao with { Fim = Agora, EncerradaEm = Agora, EncerradaPorNome = "Beto Bolsista" };
            return ManipuladorFalso.Json(HttpStatusCode.OK, DaMaquina[0]);
        };

        tela.Find(".item .botao").Click();
        tela.Find(".item [role=group] .botao").Click();

        tela.WaitForAssertion(() => Assert.Equal("Encerrada", tela.Find(".item .chip").TextContent));
        var pedido = Assert.Single(Pedidos(HttpMethod.Post, $"/manutencoes/{manutencao.Id}/encerramento"));
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        Assert.Equal(2, Listagens().Length);
        Assert.Equal("Manutenção encerrada.", tela.Find(".alerta-sucesso[role=status]").TextContent);
        Assert.Empty(tela.FindAll(".item .botao"));
    }

    [Fact]
    public void O_409_do_encerramento_mostra_o_detail_e_recarrega()
    {
        DaMaquina.Add(Manutencao(Agora, Agora.AddHours(1)));
        var tela = Abrir();
        RespostaDoEncerramento = _ => Problema(HttpStatusCode.Conflict, "A manutenção já acabou.");

        tela.Find(".item .botao").Click();
        tela.Find(".item [role=group] .botao").Click();

        tela.WaitForAssertion(() => Assert.Equal("A manutenção já acabou.", tela.Find("[role=alert]").TextContent));
        tela.WaitForAssertion(() => Assert.Equal(2, Listagens().Length));
    }

    [Fact]
    public void O_botao_do_encerramento_fica_desligado_enquanto_o_pedido_esta_no_ar()
    {
        var daPrimeira = Manutencao(Agora, Agora.AddHours(1));
        DaMaquina.Add(daPrimeira);
        var tela = Abrir();
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Caminho.EndsWith("/encerramento", StringComparison.Ordinal) ? solta.Task : anterior(pedido);

        tela.Find(".item .botao").Click();
        tela.Find(".item [role=group] .botao").Click();

        tela.WaitForAssertion(() => Assert.All(tela.FindAll(".item [role=group] .botao"), b => Assert.True(b.HasAttribute("disabled"))));
        Assert.Single(Api.Pedidos, p => p.Caminho.EndsWith("/encerramento", StringComparison.Ordinal));
        solta.SetResult(Problema(HttpStatusCode.Conflict, "A manutenção já acabou."));
        tela.WaitForAssertion(() => Assert.All(tela.FindAll(".item [role=group] .botao"), b => Assert.False(b.HasAttribute("disabled"))));
    }

    [Fact]
    public void Registrar_uma_manutencao_depois_de_encerrar_outra_tira_a_frase_do_encerramento()
    {
        DaMaquina.Add(Manutencao(Agora, Agora.AddHours(1)));
        var tela = Abrir();
        tela.Find(".item .botao").Click();
        tela.Find(".item [role=group] .botao").Click();
        tela.WaitForAssertion(() => Assert.Equal("Manutenção encerrada.", tela.Find(".alerta-sucesso[role=status]").TextContent));
        Preencher(tela);

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Manutenção registrada.", tela.Find(".painel").TextContent));
        Assert.DoesNotContain("Manutenção encerrada.", tela.Markup);
        Assert.Single(tela.FindAll(".alerta-sucesso"));
    }

    [Fact]
    public void Trocar_de_maquina_tira_a_frase_do_encerramento()
    {
        DaMaquina.Add(Manutencao(Agora, Agora.AddHours(1)));
        var tela = Abrir();
        tela.Find(".item .botao").Click();
        tela.Find(".item [role=group] .botao").Click();
        tela.WaitForAssertion(() => Assert.Equal("Manutenção encerrada.", tela.Find(".alerta-sucesso[role=status]").TextContent));

        tela.Find("#maquina").Change(Fdm2.ToString());

        tela.WaitForAssertion(() => Assert.Equal(3, Listagens().Length));
        Assert.DoesNotContain("Manutenção encerrada.", tela.Markup);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.Conflict)]
    public void Trocar_de_maquina_durante_o_encerramento_nao_mostra_o_resultado_na_maquina_nova(HttpStatusCode status)
    {
        var daPrimeira = Manutencao(Agora, Agora.AddHours(1));
        DaMaquina.Add(daPrimeira);
        var tela = Abrir();
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Caminho.EndsWith("/encerramento", StringComparison.Ordinal) ? solta.Task : anterior(pedido);
        tela.Find(".item .botao").Click();
        tela.Find(".item [role=group] .botao").Click();
        tela.WaitForAssertion(() => Assert.Single(Api.Pedidos, p => p.Caminho.EndsWith("/encerramento", StringComparison.Ordinal)));

        DaMaquina.Clear();
        DaMaquina.Add(Manutencao(Agora, Agora.AddHours(2), motivo: "Da máquina nova"));
        tela.InvokeAsync(() => Navegacao.NavigateTo($"/manutencoes?maquina={Fdm2}"));
        tela.WaitForAssertion(() => Assert.Equal(2, Listagens().Length));
        tela.WaitForAssertion(() => Assert.Single(tela.FindAll(".item .botao")));
        tela.Find(".item .botao").Click();
        tela.WaitForAssertion(() => Assert.All(tela.FindAll(".item [role=group] .botao"), b => Assert.True(b.HasAttribute("disabled"))));
        solta.SetResult(status == HttpStatusCode.OK
            ? ManipuladorFalso.Json(HttpStatusCode.OK, daPrimeira)
            : Problema(status, "A manutenção já acabou."));

        tela.WaitForAssertion(() => Assert.All(tela.FindAll(".item [role=group] .botao"), b => Assert.False(b.HasAttribute("disabled"))));
        Assert.Empty(tela.FindAll("[role=alert]"));
        Assert.DoesNotContain("Manutenção encerrada.", tela.Markup);
        Assert.Equal(2, Listagens().Length); // A lista da máquina nova não foi pedida de novo.
    }

    [Fact]
    public void O_botao_Encerrar_de_cada_item_leva_o_periodo_no_nome_acessivel()
    {
        DaMaquina.Add(Manutencao(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), motivo: "Primeira"));
        DaMaquina.Add(Manutencao(Sp(2026, 11, 29, 9), Sp(2026, 11, 29, 13), motivo: "Segunda"));

        var tela = Abrir();

        var botoes = tela.FindAll(".item .botao");
        Assert.Equal(
            ["Encerrar a manutenção de Sáb 28/11, 09:00–13:00", "Encerrar a manutenção de Dom 29/11, 09:00–13:00"],
            botoes.Select(b => b.GetAttribute("aria-label")));
        Assert.All(botoes, b => Assert.Equal("Encerrar", b.TextContent));
    }

    [Fact]
    public void O_formulario_comeca_em_Agora_sem_o_campo_de_inicio_e_com_o_aviso()
    {
        var tela = Abrir();

        Assert.True(tela.Find("#comeca-agora").HasAttribute("checked"));
        Assert.False(tela.Find("#comeca-horario").HasAttribute("checked"));
        Assert.Equal("Agora (parar a máquina)", tela.Find("label[for=comeca-agora]").TextContent);
        Assert.Equal("Num horário", tela.Find("label[for=comeca-horario]").TextContent);
        Assert.Empty(tela.FindAll("#inicio"));
        Assert.Contains("Registrar cancela toda reserva ativa no intervalo, inclusive a em andamento.", tela.Find(".painel").TextContent);
        foreach (var campo in new[] { "fim", "motivo" })
        {
            Assert.Single(tela.FindAll($"label[for={campo}]"));
        }
    }

    [Fact]
    public void O_Agora_manda_o_corpo_sem_inicio_e_com_o_fim_no_fuso_de_Sao_Paulo()
    {
        var tela = Abrir($"?maquina={Fdm2}");
        Preencher(tela, fim: "2026-11-27T19:40", motivo: "  Troca do bico ");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Registros()));
        var pedido = Registros()[0];
        Assert.Equal($"/equipamentos/{Fdm2}/manutencoes", pedido.Caminho);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        Assert.Equal("{\"fim\":\"2026-11-27T19:40:00-03:00\",\"motivo\":\"Troca do bico\"}", pedido.Corpo);
        Assert.False(Corpo(pedido).TryGetProperty("inicio", out _));
    }

    [Fact]
    public void Num_horario_manda_o_inicio_e_o_fim_convertidos_de_Sao_Paulo()
    {
        var tela = Abrir();
        tela.Find("#comeca-horario").Change(true);
        tela.Find("#inicio").Change("2026-11-28T09:00");
        Preencher(tela, fim: "2026-11-28T13:30");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Registros()));
        var corpo = Corpo(Registros()[0]);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero), corpo.GetProperty("inicio").GetDateTimeOffset().ToUniversalTime());
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 16, 30, 0, TimeSpan.Zero), corpo.GetProperty("fim").GetDateTimeOffset().ToUniversalTime());
        Assert.Equal("2026-11-28T09:00:00-03:00", corpo.GetProperty("inicio").GetString());
    }

    [Fact]
    public void Voltar_a_Agora_esconde_o_inicio_e_o_corpo_sai_sem_ele()
    {
        var tela = Abrir();
        tela.Find("#comeca-horario").Change(true);
        tela.Find("#inicio").Change("2026-11-28T09:00");
        tela.Find("#comeca-agora").Change(true);
        Preencher(tela);

        Assert.Empty(tela.FindAll("#inicio"));
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Registros()));
        Assert.False(Corpo(Registros()[0]).TryGetProperty("inicio", out _));
    }

    [Fact]
    public void Faltando_campos_a_validacao_do_formulario_avisa_e_nada_e_enviado()
    {
        var tela = Abrir();
        tela.Find("#comeca-horario").Change(true);

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Informe o início.", tela.Find("form").TextContent));
        Assert.Contains("Informe o fim.", tela.Find("form").TextContent);
        Assert.Contains("Informe o motivo.", tela.Find("form").TextContent);
        Assert.Empty(Registros());
    }

    [Fact]
    public void O_201_mostra_o_link_para_as_reservas_da_maquina_e_recarrega_a_lista()
    {
        var tela = Abrir($"?maquina={Fdm2}");
        Preencher(tela);

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Manutenção registrada.", tela.Find(".alerta-sucesso[role=status]").TextContent));
        var link = tela.Find(".alerta-sucesso a");
        Assert.Equal("Ver as reservas desta máquina", link.TextContent);
        Assert.Equal($"reservas?maquina={Fdm2}", link.GetAttribute("href"));
        tela.WaitForAssertion(() => Assert.Equal(2, Listagens().Length));
        Assert.Equal("", tela.Find("#motivo").GetAttribute("value") ?? "");
    }

    [Fact]
    public void O_409_e_o_422_mostram_o_detail()
    {
        var tela = Abrir();
        Preencher(tela);
        RespostaDoRegistro = _ => Problema(HttpStatusCode.Conflict, "Já existe uma manutenção neste intervalo.");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("Já existe uma manutenção neste intervalo.", tela.Find(".painel [role=alert]").TextContent));
        Assert.Empty(tela.FindAll(".alerta-sucesso"));
        Assert.Single(Listagens());

        RespostaDoRegistro = _ => Problema(HttpStatusCode.UnprocessableEntity, "O início não pode ser no passado.");
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("O início não pode ser no passado.", tela.Find(".painel [role=alert]").TextContent));
    }

    [Fact]
    public void O_400_mostra_os_erros_ao_lado_dos_campos()
    {
        var tela = Abrir();
        tela.Find("#comeca-horario").Change(true);
        tela.Find("#inicio").Change("2026-11-28T09:00");
        Preencher(tela);
        RespostaDoRegistro = _ => Problema(
            HttpStatusCode.BadRequest, "Um ou mais erros de validação ocorreram.",
            new { Errors = new Dictionary<string, string[]> { ["fim"] = ["O fim precisa ser depois do início."], ["motivo"] = ["O motivo pode ter até 500 caracteres."] } });

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("O fim precisa ser depois do início.", tela.Find("#fim").ParentElement!.TextContent));
        Assert.Contains("O motivo pode ter até 500 caracteres.", tela.Find("#motivo").ParentElement!.TextContent);
    }

    [Fact]
    public void O_botao_do_registro_fica_desligado_enquanto_o_pedido_esta_no_ar()
    {
        var tela = Abrir();
        Preencher(tela);
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post ? solta.Task : anterior(pedido);

        tela.Find("form").Submit();
        tela.WaitForAssertion(() => Assert.True(tela.Find("form button[type=submit]").HasAttribute("disabled")));
        tela.Find("form").Submit();

        Assert.Single(Api.Pedidos, p => p.Metodo == HttpMethod.Post);
        solta.SetResult(ManipuladorFalso.Json(HttpStatusCode.Created, new { }));
        tela.WaitForAssertion(() => Assert.False(tela.Find("form button[type=submit]").HasAttribute("disabled")));
    }

    [Fact]
    public void Sem_conexao_mostra_a_mensagem_do_servidor()
    {
        ComSessao(new RespostaDeLogin("token-de-teste", AgoraInicial.AddMinutes(60), Beto));
        Api.Responder = _ => throw new HttpRequestException("sem rede");
        Navegacao.NavigateTo("/manutencoes");

        var tela = Render<Manutencoes>();

        tela.WaitForAssertion(() => Assert.Contains("Não foi possível falar com o servidor.", tela.Markup));
        Assert.Empty(tela.FindAll(".item"));
    }

    // O app inteiro: o roteador, o papel da página e o NotAuthorized (item 1 do Foco).
    private IRenderedComponent<App> AbrirApp(string caminho)
    {
        Navegacao.NavigateTo(caminho);
        return Render<App>();
    }

    [Fact]
    public void O_usuario_que_digita_manutencoes_ve_o_aviso_sem_ir_ao_login_e_sem_pedido_a_API()
    {
        ComSessao(NovaResposta(Papel.Usuario));

        var app = AbrirApp("/manutencoes");

        app.WaitForAssertion(() => Assert.Contains("Esta página não é do seu papel.", app.Markup));
        Assert.Equal("/manutencoes", Caminho);
        Assert.Empty(app.FindAll("form"));
        Assert.Empty(Api.Pedidos);
    }

    [Theory]
    [InlineData(Papel.Equipe)]
    [InlineData(Papel.Coordenacao)]
    public void A_equipe_e_a_coordenacao_abrem_a_pagina(Papel papel)
    {
        ComSessao(NovaResposta(papel));

        var app = AbrirApp("/manutencoes");

        app.WaitForAssertion(() => Assert.Equal("Manutenções", app.Find("h1").TextContent));
        Assert.DoesNotContain("Esta página não é do seu papel.", app.Markup);
        Assert.Equal("/manutencoes", Caminho);
    }
}
