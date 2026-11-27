using System.Net;
using Bunit;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// A agenda semanal (itens 4 e 7 do Foco do plano do 1.8). O relógio é uma sexta, 27/11/2026, 17:40 em São Paulo;
/// a semana aberta é a de 23 a 29/11.
/// </summary>
public class AgendaTests : ContextoDaAgenda
{
    private static string Dia(IRenderedComponent<Agenda> tela, string dia, string seletor = "") =>
        tela.Find($".dia-col[data-dia='{dia}'] {seletor}".TrimEnd()).TextContent;

    private IRenderedComponent<Agenda> Abrir(string consulta = "", Papel papel = Papel.Usuario)
    {
        ComSessao(NovaResposta(papel));
        return AbrirAgenda(consulta);
    }

    [Fact]
    public void Abre_a_primeira_maquina_ativa_e_pede_a_semana_em_UTC_com_a_data_bem_codificada()
    {
        Abrir();

        var pedido = Assert.Single(PedidosDeAgenda());
        Assert.Equal($"/equipamentos/{Fdm1}/agenda", pedido.Caminho);
        Assert.Equal("2026-11-23T03:00:00Z", Parametro(pedido, "de"));
        Assert.Equal("2026-11-30T03:00:00Z", Parametro(pedido, "ate"));
        // Os dois-pontos vão codificados na URL.
        Assert.Equal("?de=2026-11-23T03%3A00%3A00Z&ate=2026-11-30T03%3A00%3A00Z", pedido.Consulta);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        // O catálogo vem dos dois endpoints.
        Assert.Contains(Api.Pedidos, p => p.Caminho == "/tipos-de-equipamento");
        Assert.Contains(Api.Pedidos, p => p.Caminho == "/equipamentos");
    }

    [Fact]
    public void Abre_a_maquina_e_a_semana_da_URL()
    {
        Abrir($"?maquina={Fdm3}&semana=2026-12-02");

        var pedido = Assert.Single(PedidosDeAgenda());
        Assert.Equal($"/equipamentos/{Fdm3}/agenda", pedido.Caminho);
        Assert.Equal("2026-11-30T03:00:00Z", Parametro(pedido, "de"));
        Assert.Equal("2026-12-07T03:00:00Z", Parametro(pedido, "ate"));
    }

    [Fact]
    public void Mostra_a_semana_a_nota_do_fuso_e_o_dia_da_semana_de_cada_coluna()
    {
        var tela = Abrir();

        Assert.Contains("23 – 29 nov 2026", tela.Find(".semana-texto").TextContent);
        Assert.Contains("Horários de São Paulo", tela.Markup);
        var cabecalhos = tela.FindAll(".dia-aba").Select(c => c.TextContent.Trim()).ToList();
        Assert.Equal(["Seg 23/11", "Ter 24/11", "Qua 25/11", "Qui 26/11", "Sex 27/11", "Sáb 28/11", "Dom 29/11"], cabecalhos);
    }

    [Fact]
    public void A_seta_para_frente_anda_7_dias_e_refaz_o_pedido()
    {
        var tela = Abrir();

        tela.FindAll("button").First(b => b.TextContent == "›").Click();

        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeAgenda().Length));
        Assert.Equal($"/agenda?maquina={Fdm1}&semana=2026-11-30", Caminho);
        var pedido = PedidosDeAgenda()[1];
        Assert.Equal("2026-11-30T03:00:00Z", Parametro(pedido, "de"));
        Assert.Equal("2026-12-07T03:00:00Z", Parametro(pedido, "ate"));
        Assert.Contains("30 nov – 6 dez 2026", tela.Find(".semana-texto").TextContent);
    }

    [Fact]
    public void A_seta_para_tras_e_o_Hoje_voltam()
    {
        var tela = Abrir();

        tela.FindAll("button").First(b => b.TextContent == "‹").Click();
        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeAgenda().Length));
        Assert.Equal("2026-11-16T03:00:00Z", Parametro(PedidosDeAgenda()[1], "de"));

        tela.FindAll("button").First(b => b.TextContent == "Hoje").Click();
        tela.WaitForAssertion(() => Assert.Equal(3, PedidosDeAgenda().Length));
        Assert.Equal("2026-11-23T03:00:00Z", Parametro(PedidosDeAgenda()[2], "de"));
        Assert.Equal($"/agenda?maquina={Fdm1}&semana=2026-11-23", Caminho);
    }

    [Fact]
    public void Uma_reserva_de_22h_as_2h_aparece_em_dois_dias()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 22), Sp(2026, 11, 29, 2), minha: true));

        var tela = Abrir();

        var sabado = tela.Find(".dia-col[data-dia='2026-11-28'] .ev");
        Assert.Contains("Sua reserva", sabado.TextContent);
        Assert.Contains("22:00–24:00", sabado.TextContent);
        Assert.Contains("continua no dia seguinte", sabado.TextContent);
        Assert.Contains("corta-baixo", sabado.ClassName);
        var domingo = tela.Find(".dia-col[data-dia='2026-11-29'] .ev");
        Assert.Contains("00:00–02:00", domingo.TextContent);
        Assert.Contains("continua do dia anterior", domingo.TextContent);
        Assert.Contains("corta-cima", domingo.ClassName);
        Assert.Equal(2, tela.FindAll(".ev").Count);
    }

    [Fact]
    public void Uma_reserva_que_comecou_no_domingo_anterior_aparece_cortada_na_segunda_00h()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 22, 22), Sp(2026, 11, 23, 3), minha: true));

        var tela = Abrir();

        var bloco = Assert.Single(tela.FindAll(".ev"));
        Assert.Equal("2026-11-23", bloco.ParentElement!.GetAttribute("data-dia"));
        Assert.Contains("00:00–03:00", bloco.TextContent);
        Assert.Contains("corta-cima", bloco.ClassName);
        Assert.Contains("top:0%", bloco.GetAttribute("style"));
    }

    [Fact]
    public void O_domingo_das_23h_a_meia_noite_nao_cai_na_segunda()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 29, 23), Sp(2026, 11, 30, 0), minha: true));

        var tela = Abrir();

        var bloco = Assert.Single(tela.FindAll(".ev"));
        Assert.Equal("2026-11-29", bloco.ParentElement!.GetAttribute("data-dia"));
        Assert.Contains("23:00–24:00", bloco.TextContent);
        Assert.DoesNotContain("corta-baixo", bloco.ClassName);
    }

    [Fact]
    public void Cada_tipo_de_bloco_diz_o_que_e_com_texto()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), minha: true));
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 29, 9), Sp(2026, 11, 29, 11)));
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 29, 14), Sp(2026, 11, 29, 16), FinalidadeDaReserva.DemandaDoParque));
        ManutencoesDaAgenda.Add(new(Guid.NewGuid(), Sp(2026, 11, 28, 15), Sp(2026, 11, 28, 18), "Troca do bico"));

        var tela = Abrir();

        var sabado = tela.FindAll(".dia-col[data-dia='2026-11-28'] .ev");
        Assert.Equal(2, sabado.Count);
        Assert.Contains("Sua reserva", sabado[0].TextContent);
        Assert.Contains("minha", sabado[0].ClassName);
        Assert.Contains("Manutenção", sabado[1].TextContent);
        Assert.Contains("Troca do bico", sabado[1].TextContent);
        Assert.Contains("15:00–18:00", sabado[1].TextContent);
        Assert.Contains("manut", sabado[1].ClassName);

        var domingo = tela.FindAll(".dia-col[data-dia='2026-11-29'] .ev");
        Assert.Contains("Ocupada", domingo[0].TextContent);
        Assert.Contains("outra", domingo[0].ClassName);
        Assert.Contains("Demanda do parque", domingo[1].TextContent);
        Assert.Contains("parque", domingo[1].ClassName);
    }

    private void ComDemandaDaCarla() =>
        ReservasDaAgenda.Add(Reserva(
            Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 11), FinalidadeDaReserva.DemandaDoParque,
            operador: "Carla Bolsista", solicitante: "Prof. Dias"));

    [Fact]
    public void A_Equipe_ve_o_operador_e_o_solicitante()
    {
        ComDemandaDaCarla();

        var tela = Abrir(papel: Papel.Equipe);

        var bloco = tela.Find(".ev");
        Assert.Contains("Demanda do parque", bloco.TextContent);
        Assert.Contains("Carla Bolsista", bloco.TextContent);
        Assert.Contains("para Prof. Dias", bloco.TextContent);
    }

    [Fact]
    public void O_Usuario_nao_ve_o_operador_nem_o_solicitante_mesmo_que_o_JSON_os_traga()
    {
        ComDemandaDaCarla();

        var tela = Abrir(papel: Papel.Usuario);

        var bloco = tela.Find(".ev");
        Assert.Contains("Demanda do parque", bloco.TextContent);
        Assert.DoesNotContain("Carla Bolsista", bloco.TextContent);
        Assert.DoesNotContain("Prof. Dias", bloco.TextContent);
    }

    [Fact]
    public void A_Equipe_ve_o_operador_numa_reserva_pessoal_ocupada()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 11), operador: "Ana Aluna"));

        var tela = Abrir(papel: Papel.Coordenacao);

        var bloco = tela.Find(".ev");
        Assert.Contains("Ocupada", bloco.TextContent);
        Assert.Contains("Ana Aluna", bloco.TextContent);
    }

    [Fact]
    public void Hoje_vem_marcado_o_passado_sombreado_e_ha_a_linha_do_agora()
    {
        var tela = Abrir();

        var hoje = tela.Find(".dia-aba.hoje");
        Assert.Contains("Sex 27/11", hoje.TextContent);
        Assert.Equal("date", hoje.GetAttribute("aria-current"));
        Assert.Single(tela.FindAll(".dia-aba[aria-current=date]"));
        Assert.All(["2026-11-23", "2026-11-24", "2026-11-25", "2026-11-26"], d =>
            Assert.Contains("passado", tela.Find($".dia-col[data-dia='{d}']").ClassName));
        Assert.DoesNotContain("passado", tela.Find(".dia-col[data-dia='2026-11-28']").ClassName);
        Assert.Contains("hoje", tela.Find(".dia-col[data-dia='2026-11-27']").ClassName);

        // 17:40 = 1060 minutos de 1440 = 73,6111% da altura do dia.
        Assert.Contains("height:73.6111%", tela.Find(".dia-col.hoje .sombra").GetAttribute("style"));
        Assert.Contains("top:73.6111%", tela.Find(".dia-col.hoje .agora").GetAttribute("style"));
        Assert.Single(tela.FindAll(".agora"));
    }

    [Fact]
    public void Uma_semana_futura_nao_tem_hoje_nem_passado_nem_linha_do_agora()
    {
        var tela = Abrir("?semana=2026-12-07");

        Assert.Empty(tela.FindAll(".dia-aba.hoje"));
        Assert.Empty(tela.FindAll(".dia-col.passado"));
        Assert.Empty(tela.FindAll(".agora"));
        Assert.Empty(tela.FindAll(".sombra"));
    }

    [Fact]
    public void Maquina_inativa_mostra_a_agenda_e_o_formulario_avisa_que_nao_aceita_reservas()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));

        var tela = Abrir($"?maquina={ScannerInativo}");

        Assert.Equal(7, tela.FindAll(".dia-col").Count);
        Assert.Single(tela.FindAll(".ev"));
        Assert.Contains("Scanner 3D está inativa e não aceita reservas novas.", tela.Find(".painel-reserva").TextContent);
        Assert.Empty(tela.FindAll("form"));
    }

    [Fact]
    public void As_maquinas_inativas_vem_marcadas_no_seletor()
    {
        var tela = Abrir($"?maquina={ScannerInativo}");

        var opcoes = tela.FindAll("#maquina option").Select(o => o.TextContent).ToList();
        Assert.Equal(["Impressora de resina", "Scanner 3D (inativa)"], opcoes);
        Assert.Equal(["Impressora FDM", "Impressora de resina"], tela.FindAll("#tipo option").Select(o => o.TextContent));
        Assert.Equal("Scanner 3D (inativa)", tela.Find("#maquina option[selected]").TextContent);
    }

    [Fact]
    public void Trocar_a_maquina_ou_o_tipo_abre_a_agenda_da_escolhida_na_mesma_semana()
    {
        var tela = Abrir();

        tela.Find("#maquina").Change(Fdm2.ToString());
        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeAgenda().Length));
        Assert.Equal($"/equipamentos/{Fdm2}/agenda", PedidosDeAgenda()[1].Caminho);
        Assert.Equal("2026-11-23T03:00:00Z", Parametro(PedidosDeAgenda()[1], "de"));

        tela.Find("#tipo").Change(TipoResina.ToString());
        tela.WaitForAssertion(() => Assert.Equal(3, PedidosDeAgenda().Length));
        // A primeira ativa do tipo.
        Assert.Equal($"/equipamentos/{Resina}/agenda", PedidosDeAgenda()[2].Caminho);
    }

    [Fact]
    public void Clicar_numa_hora_vazia_no_futuro_preenche_o_formulario_com_aquela_hora_e_mais_uma()
    {
        var tela = Abrir();

        tela.Find("button[aria-label='Reservar Sáb 28/11 às 09:00']").Click();

        Assert.Equal("2026-11-28T09:00:00", tela.Find("#inicio").GetAttribute("value"));
        Assert.Equal("2026-11-28T10:00:00", tela.Find("#fim").GetAttribute("value"));
    }

    [Fact]
    public void Clicar_numa_hora_passada_nao_preenche_nada()
    {
        var tela = Abrir();

        // 17:00 de hoje já começou (são 17:40); 10:00 de quarta já passou.
        foreach (var rotulo in new[] { "Reservar Sex 27/11 às 17:00", "Reservar Qua 25/11 às 10:00" })
        {
            var botao = tela.Find($"button[aria-label='{rotulo}']");
            Assert.True(botao.HasAttribute("disabled"));
            botao.Click();
        }

        Assert.Equal("", tela.Find("#inicio").GetAttribute("value") ?? "");
        Assert.Equal("", tela.Find("#fim").GetAttribute("value") ?? "");
        // A próxima hora de hoje já vale.
        Assert.False(tela.Find("button[aria-label='Reservar Sex 27/11 às 18:00']").HasAttribute("disabled"));
    }

    [Fact]
    public void As_horas_cobertas_por_um_bloco_nao_tem_botao_de_reservar()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 11)));

        var tela = Abrir();

        Assert.Empty(tela.FindAll("button[aria-label='Reservar Sáb 28/11 às 09:00']"));
        Assert.Empty(tela.FindAll("button[aria-label='Reservar Sáb 28/11 às 10:00']"));
        Assert.NotEmpty(tela.FindAll("button[aria-label='Reservar Sáb 28/11 às 11:00']"));
        Assert.NotEmpty(tela.FindAll("button[aria-label='Reservar Sáb 28/11 às 08:00']"));
    }

    [Fact]
    public void No_celular_as_7_colunas_ficam_no_HTML_e_o_dia_ativo_e_hoje()
    {
        var tela = Abrir();

        Assert.Equal(7, tela.FindAll(".dia-col").Count);
        var ativas = tela.FindAll(".dia-col.ativo");
        Assert.Equal("2026-11-27", Assert.Single(ativas).GetAttribute("data-dia"));
        var aba = Assert.Single(tela.FindAll(".dia-aba.ativo"));
        Assert.Equal("true", aba.GetAttribute("aria-pressed"));
        Assert.Equal("button", aba.TagName.ToLowerInvariant());
        Assert.Equal(6, tela.FindAll(".dia-aba[aria-pressed=false]").Count);
    }

    [Fact]
    public void As_abas_dos_dias_trocam_o_dia_ativo_sem_novo_pedido()
    {
        var tela = Abrir();

        tela.FindAll(".dia-aba").First(a => a.TextContent.Contains("Seg 23/11")).Click();

        Assert.Equal("2026-11-23", Assert.Single(tela.FindAll(".dia-col.ativo")).GetAttribute("data-dia"));
        Assert.Equal("true", Assert.Single(tela.FindAll(".dia-aba[aria-pressed=true]")).GetAttribute("aria-pressed"));
        Assert.Single(PedidosDeAgenda());
    }

    [Fact]
    public void Numa_semana_sem_hoje_o_dia_ativo_e_a_segunda()
    {
        var tela = Abrir("?semana=2026-12-02");

        Assert.Equal("2026-11-30", Assert.Single(tela.FindAll(".dia-col.ativo")).GetAttribute("data-dia"));
    }

    [Fact]
    public void Os_campos_e_os_controles_tem_label_e_sao_botoes_de_verdade()
    {
        var tela = Abrir();

        Assert.Equal("Tipo", tela.Find("label[for=tipo]").TextContent);
        Assert.Equal("Máquina", tela.Find("label[for=maquina]").TextContent);
        Assert.Equal("Início", tela.Find("label[for=inicio]").TextContent);
        Assert.Equal("Fim", tela.Find("label[for=fim]").TextContent);
        Assert.Contains("Descrição", tela.Find("label[for=descricao]").TextContent);
        // Nada clicável é div ou span: toda ação é um botão.
        Assert.Empty(tela.FindAll("[onclick]:not(button)"));
        Assert.All(tela.FindAll(".dia-aba, .vaga, .seta, .hoje-bt"), e => Assert.Equal("button", e.TagName.ToLowerInvariant()));
    }

    [Fact]
    public void A_legenda_diz_os_quatro_tipos_de_bloco_com_texto()
    {
        var tela = Abrir();

        var legenda = tela.FindAll(".legenda li").Select(li => li.TextContent).ToList();
        Assert.Equal(["Sua reserva", "Ocupada", "Demanda do parque", "Manutenção"], legenda);
    }

    [Fact]
    public void Falha_de_rede_na_agenda_mostra_a_mensagem()
    {
        var tela = Abrir();
        Api.Responder = pedido =>
            pedido.Caminho.EndsWith("/agenda", StringComparison.Ordinal)
                ? throw new HttpRequestException("sem rede")
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

        tela.FindAll("button").First(b => b.TextContent == "›").Click();

        tela.WaitForAssertion(() => Assert.Contains("Não foi possível falar com o servidor.", tela.Markup));
    }

    [Fact]
    public void Depois_de_uma_falha_da_agenda_o_botao_Tentar_de_novo_refaz_o_pedido()
    {
        var tela = Abrir();
        var padrao = Api.Responder;
        Api.Responder = pedido => pedido.Caminho.EndsWith("/agenda", StringComparison.Ordinal)
            ? Task.FromResult(Problema(HttpStatusCode.InternalServerError, "Erro no servidor."))
            : padrao(pedido);
        tela.FindAll("button").First(b => b.TextContent == "›").Click();
        tela.WaitForAssertion(() => Assert.Single(tela.FindAll("[role=alert]")));
        Assert.Equal(2, PedidosDeAgenda().Length);
        Api.Responder = padrao;

        tela.FindAll("button").First(b => b.TextContent == "Tentar de novo").Click();

        tela.WaitForAssertion(() => Assert.Equal(7, tela.FindAll(".dia-col").Count));
        Assert.Empty(tela.FindAll("[role=alert]"));
        Assert.Equal(3, PedidosDeAgenda().Length);
        // Pediu a mesma semana que tinha falhado.
        Assert.Equal(Parametro(PedidosDeAgenda()[1], "de"), Parametro(PedidosDeAgenda()[2], "de"));
    }

    [Fact]
    public void Depois_de_uma_falha_do_catalogo_o_botao_Tentar_de_novo_carrega_o_catalogo_e_a_agenda()
    {
        ComSessao();
        var padrao = Api.Responder;
        Api.Responder = pedido => pedido.Caminho == "/tipos-de-equipamento"
            ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError))
            : padrao(pedido);
        var tela = AbrirAgenda();
        Assert.Contains("Não foi possível carregar as máquinas.", tela.Markup);
        Assert.Empty(PedidosDeAgenda());
        Api.Responder = padrao;

        tela.FindAll("button").First(b => b.TextContent == "Tentar de novo").Click();

        tela.WaitForAssertion(() => Assert.Equal(7, tela.FindAll(".dia-col").Count));
        Assert.Equal(2, Api.Pedidos.Count(p => p.Caminho == "/tipos-de-equipamento"));
        Assert.Single(PedidosDeAgenda());
    }

    [Fact]
    public void O_title_do_bloco_traz_o_texto_inteiro_com_o_operador_para_a_Equipe()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 10), Sp(2026, 11, 28, 11), operador: "Carla Coordenadora"));

        var tela = Abrir(papel: Papel.Equipe);

        Assert.Equal("Ocupada · 10:00–11:00 · Carla Coordenadora", tela.Find(".ev").GetAttribute("title"));
    }

    [Fact]
    public void O_title_do_bloco_nao_traz_o_operador_para_o_Usuario()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 10), Sp(2026, 11, 28, 11), operador: "Carla Coordenadora"));

        var tela = Abrir(papel: Papel.Usuario);

        var titulo = tela.Find(".ev").GetAttribute("title");
        Assert.Equal("Ocupada · 10:00–11:00", titulo);
        Assert.DoesNotContain("Carla", titulo);
    }

    [Fact]
    public void O_title_inclui_o_solicitante_e_a_continuacao_e_o_da_manutencao_traz_o_motivo()
    {
        ReservasDaAgenda.Add(Reserva(
            Sp(2026, 11, 28, 22), Sp(2026, 11, 29, 2), FinalidadeDaReserva.DemandaDoParque,
            operador: "Carla Bolsista", solicitante: "Prof. Dias"));
        ManutencoesDaAgenda.Add(new(Guid.NewGuid(), Sp(2026, 11, 27, 9), Sp(2026, 11, 27, 10), "Troca do bico"));

        var tela = Abrir(papel: Papel.Equipe);

        Assert.Equal(
            "Demanda do parque · 22:00–24:00 · Carla Bolsista · para Prof. Dias · continua no dia seguinte",
            tela.Find(".dia-col[data-dia=\"2026-11-28\"] .ev").GetAttribute("title"));
        Assert.Equal("Manutenção · 09:00–10:00 · Troca do bico", tela.Find(".ev.manut").GetAttribute("title"));
    }

    [Fact]
    public void A_propria_demanda_do_parque_diz_que_e_demanda_e_mantem_a_cor_de_Sua_reserva()
    {
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 11), FinalidadeDaReserva.DemandaDoParque, minha: true));
        ReservasDaAgenda.Add(Reserva(Sp(2026, 11, 28, 13), Sp(2026, 11, 28, 15), minha: true));

        var tela = Abrir(papel: Papel.Equipe);

        var blocos = tela.FindAll(".ev");
        Assert.Equal("Sua reserva · Demanda do parque", blocos[0].QuerySelector("b")!.TextContent);
        Assert.Contains("minha", blocos[0].ClassName);
        Assert.DoesNotContain("parque", blocos[0].ClassName);
        Assert.Equal("Sua reserva", blocos[1].QuerySelector("b")!.TextContent);
        Assert.Equal("Sua reserva · Demanda do parque · 09:00–11:00", blocos[0].GetAttribute("title"));
    }

    [Fact]
    public void Clicar_numa_hora_vazia_poe_o_foco_no_campo_Inicio()
    {
        var tela = Abrir();
        Assert.Empty(JSInterop.Invocations[FocoDoBlazor]);

        tela.Find("button[aria-label=\"Reservar Sáb 28/11 às 09:00\"]").Click();

        var chamada = Assert.Single(JSInterop.Invocations[FocoDoBlazor]);
        var elemento = Assert.IsType<Microsoft.AspNetCore.Components.ElementReference>(chamada.Arguments[0]);
        // O bUnit não escreve o id da referência no HTML: não dá para casá-lo com o #inicio (limitação do teste).
        Assert.False(string.IsNullOrEmpty(elemento.Id));
    }

    [Fact]
    public void Na_maquina_inativa_clicar_numa_hora_nao_tenta_focar_nada()
    {
        var tela = Abrir($"?maquina={ScannerInativo}");

        tela.Find("button[aria-label=\"Reservar Sáb 28/11 às 09:00\"]").Click();

        Assert.Empty(JSInterop.Invocations[FocoDoBlazor]);
        Assert.Empty(tela.FindAll("#inicio"));
    }
}
