using System.Net;
using System.Text.Json;
using Bunit;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Contratos.Manutencoes;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using AgendaPage = ReservaMakerspace.Web.Pages.Agenda;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// Reservar pela agenda e as respostas da API viradas em explicação (item 5 do Foco do plano do 1.8, decisão 8).
/// </summary>
public class ReservarTests : ContextoDaAgenda
{
    private IRenderedComponent<AgendaPage> Abrir(Papel papel = Papel.Usuario, string consulta = "")
    {
        ComSessao(NovaResposta(papel));
        return AbrirAgenda(consulta);
    }

    private static void Preencher(IRenderedComponent<AgendaPage> tela, string inicio = "2026-11-28T09:00", string fim = "2026-11-28T13:00")
    {
        tela.Find("#inicio").Change(inicio);
        tela.Find("#fim").Change(fim);
    }

    private static void Enviar(IRenderedComponent<AgendaPage> tela) => tela.Find("form").Submit();

    private static JsonElement Corpo(PedidoRegistrado pedido) => JsonDocument.Parse(pedido.Corpo!).RootElement;

    private static string Alerta(IRenderedComponent<AgendaPage> tela) => tela.Find(".painel-reserva .alerta").TextContent;

    private static List<string> Botoes(IRenderedComponent<AgendaPage> tela) =>
        tela.FindAll(".painel-reserva .alerta button").Select(b => b.TextContent).ToList();

    [Fact]
    public void O_corpo_sai_com_o_horario_de_Sao_Paulo_e_o_id_da_maquina_aberta_como_projeto_pessoal()
    {
        var tela = Abrir(consulta: $"?maquina={Fdm2}");
        Preencher(tela);
        tela.Find("#descricao").Change("  Suporte de celular ");

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.Single(PedidosDeReserva()));
        var pedido = PedidosDeReserva()[0];
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        var corpo = Corpo(pedido);
        Assert.Equal(Fdm2, corpo.GetProperty("equipamentoId").GetGuid());
        // 09:00 e 13:00 em São Paulo: o texto sai com o deslocamento -03:00.
        Assert.Equal("2026-11-28T09:00:00-03:00", corpo.GetProperty("inicio").GetString());
        Assert.Equal("2026-11-28T13:00:00-03:00", corpo.GetProperty("fim").GetString());
        Assert.Equal(Sp(2026, 11, 28, 9), corpo.GetProperty("inicio").GetDateTimeOffset());
        Assert.Equal("ProjetoPessoal", corpo.GetProperty("finalidade").GetString());
        Assert.Equal("Suporte de celular", corpo.GetProperty("descricao").GetString());
        Assert.False(corpo.TryGetProperty("solicitante", out var s) && s.ValueKind != JsonValueKind.Null);
        Assert.False(corpo.TryGetProperty("motivoDesmarcacao", out var m) && m.ValueKind != JsonValueKind.Null);
    }

    [Fact]
    public void O_Usuario_nao_ve_a_finalidade_nem_o_solicitante()
    {
        var tela = Abrir();

        Assert.Empty(tela.FindAll("#finalidade"));
        Assert.Empty(tela.FindAll("#solicitante"));
        Assert.DoesNotContain("Demanda do parque", tela.Find(".painel-reserva").TextContent);
    }

    [Fact]
    public void A_Equipe_escolhe_a_finalidade_e_na_demanda_informa_o_solicitante()
    {
        var tela = Abrir(Papel.Equipe);
        Assert.Empty(tela.FindAll("#solicitante"));
        Preencher(tela);
        tela.Find("#finalidade").Change("DemandaDoParque");
        Assert.Equal("Solicitante", tela.Find("label[for=solicitante]").TextContent);
        tela.Find("#solicitante").Change("Prof. Dias");

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.Single(PedidosDeReserva()));
        var corpo = Corpo(PedidosDeReserva()[0]);
        Assert.Equal("DemandaDoParque", corpo.GetProperty("finalidade").GetString());
        Assert.Equal("Prof. Dias", corpo.GetProperty("solicitante").GetString());
    }

    [Fact]
    public void Campos_vazios_mostram_as_mensagens_dos_Contratos_e_nao_chamam_a_API()
    {
        var tela = Abrir();

        Enviar(tela);

        var mensagens = tela.FindAll(".painel-reserva .validation-message").Select(m => m.TextContent).ToList();
        Assert.Contains("Informe o início.", mensagens);
        Assert.Contains("Informe o fim.", mensagens);
        Assert.Empty(PedidosDeReserva());
    }

    [Fact]
    public void O_201_mostra_o_sucesso_limpa_o_formulario_e_recarrega_a_agenda()
    {
        var tela = Abrir();
        Preencher(tela);
        Assert.Single(PedidosDeAgenda());

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeAgenda().Length));
        Assert.Contains(
            "Reserva criada: Impressora FDM 1, Sáb 28/11, 09:00–13:00.", tela.Find(".painel-reserva .alerta-sucesso").TextContent);
        Assert.Equal("", tela.Find("#inicio").GetAttribute("value") ?? "");
        Assert.Equal("", tela.Find("#fim").GetAttribute("value") ?? "");
        Assert.False(tela.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public void Clicar_numa_hora_vazia_apaga_a_mensagem_de_sucesso_anterior()
    {
        var tela = Abrir();
        Preencher(tela);
        Enviar(tela);
        tela.WaitForAssertion(() => Assert.Single(tela.FindAll(".painel-reserva .alerta-sucesso")));

        tela.Find("button[aria-label=\"Reservar Sáb 28/11 às 15:00\"]").Click();

        Assert.Empty(tela.FindAll(".painel-reserva .alerta-sucesso"));
        Assert.Equal("2026-11-28T15:00:00", tela.Find("#inicio").GetAttribute("value"));
    }

    [Fact]
    public void O_botao_fica_desligado_enquanto_o_pedido_esta_no_ar()
    {
        var liberar = new TaskCompletionSource<HttpResponseMessage>();
        var tela = Abrir();
        Preencher(tela);
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post ? liberar.Task : Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.True(tela.Find("button[type=submit]").HasAttribute("disabled")));
        Assert.Equal("Reservando…", tela.Find("button[type=submit]").TextContent);

        liberar.SetResult(Problema(HttpStatusCode.UnprocessableEntity, "Falta treinamento."));

        tela.WaitForAssertion(() => Assert.False(tela.Find("button[type=submit]").HasAttribute("disabled")));
    }

    [Fact]
    public void Enviar_duas_vezes_enquanto_o_pedido_esta_no_ar_manda_um_POST_so()
    {
        var liberar = new TaskCompletionSource<HttpResponseMessage>();
        var tela = Abrir();
        Preencher(tela);
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post ? liberar.Task : Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

        Enviar(tela);
        tela.WaitForAssertion(() => Assert.True(tela.Find("button[type=submit]").HasAttribute("disabled")));
        Enviar(tela);

        Assert.Single(PedidosDeReserva());
        liberar.SetResult(Criada(Assert.Single(PedidosDeReserva())));
        tela.WaitForAssertion(() => Assert.False(tela.Find("button[type=submit]").HasAttribute("disabled")));
        Assert.Single(PedidosDeReserva());
    }

    [Fact]
    public void O_400_mostra_os_erros_ao_lado_de_cada_campo()
    {
        RespostaDoPost = _ => ManipuladorFalso.Json(HttpStatusCode.BadRequest, new
        {
            title = "Um ou mais erros de validação ocorreram.",
            status = 400,
            errors = new Dictionary<string, string[]>
            {
                ["fim"] = ["O fim precisa ser depois do início."],
                ["descricao"] = ["A descrição pode ter até 500 caracteres."],
            },
        });
        var tela = Abrir();
        Preencher(tela, fim: "2026-11-28T08:00");

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll("#fim ~ .validation-message")));
        Assert.Equal("O fim precisa ser depois do início.", tela.Find("#fim ~ .validation-message").TextContent);
        Assert.Equal("A descrição pode ter até 500 caracteres.", tela.Find("#descricao ~ .validation-message").TextContent);
        Assert.Empty(tela.FindAll("#inicio ~ .validation-message"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "Você não tem treinamento válido nesta máquina.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "Você já tem 2 reservas pessoais ativas.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "A duração máxima é de 12 horas.")]
    public void O_403_e_o_422_mostram_o_detail_da_API(HttpStatusCode status, string detalhe)
    {
        RespostaDoPost = _ => Problema(status, detalhe);
        var tela = Abrir();
        Preencher(tela);

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.Equal(detalhe, tela.Find(".painel-reserva .alerta p").TextContent));
        Assert.Empty(tela.FindAll(".alerta-sucesso"));
        Assert.Single(PedidosDeAgenda());
    }

    [Fact]
    public void Falha_de_rede_mostra_a_mensagem()
    {
        RespostaDoPost = _ => throw new HttpRequestException("sem rede");
        var tela = Abrir();
        Preencher(tela);

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.Equal("Não foi possível falar com o servidor.", tela.Find(".painel-reserva .alerta").TextContent));
        Assert.False(tela.Find("button[type=submit]").HasAttribute("disabled"));
    }

    private static ManutencaoNaAgenda ManutencaoDas(int de, int ate, string motivo, int dia = 28, int diaFim = 0) =>
        new ManutencaoNaAgenda(Guid.NewGuid(), Sp(2026, 11, dia, de), Sp(2026, 11, diaFim == 0 ? dia : diaFim, ate), motivo);

    [Fact]
    public void O_409_de_manutencao_explica_o_horario_e_o_motivo()
    {
        RespostaDoPost = _ => Problema(HttpStatusCode.Conflict, "A máquina está em manutenção nesse horário.", new
        {
            Conflitos = Array.Empty<ReservaNaAgenda>(),
            MaquinasLivres = Array.Empty<EquipamentoResposta>(),
            Manutencoes = new[] { ManutencaoDas(10, 16, "Troca do bico") },
        });
        var tela = Abrir();
        Preencher(tela);

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.Contains(
            "A Impressora FDM 1 está em manutenção das 10:00 às 16:00 (Troca do bico).", Alerta(tela)));
        // O detail genérico da manutenção não se repete, e não há o que oferecer.
        Assert.DoesNotContain("A máquina está em manutenção nesse horário.", Alerta(tela));
        Assert.Empty(Botoes(tela));
        Assert.Empty(tela.FindAll("#motivo"));
    }

    [Fact]
    public void O_409_de_manutencao_que_atravessa_o_dia_diz_os_dois_dias()
    {
        RespostaDoPost = _ => Problema(HttpStatusCode.Conflict, "A máquina está em manutenção nesse horário.", new
        {
            Conflitos = Array.Empty<ReservaNaAgenda>(),
            MaquinasLivres = Array.Empty<EquipamentoResposta>(),
            Manutencoes = new[] { ManutencaoDas(22, 6, "Calibração", dia: 28, diaFim: 29) },
        });
        var tela = Abrir();
        Preencher(tela);

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.Contains(
            "A Impressora FDM 1 está em manutenção de Sáb 28/11 22:00 a Dom 29/11 06:00 (Calibração).", Alerta(tela)));
    }

    private static object LivresDoTipo(params EquipamentoResposta[] livres) => livres;

    [Fact]
    public void O_409_com_maquina_livre_oferece_um_botao_que_repete_o_pedido_nela_e_abre_a_agenda_dela()
    {
        var chamada = 0;
        RespostaDoPost = pedido => ++chamada == 1
            ? Problema(HttpStatusCode.Conflict, "A máquina já tem uma reserva ativa nesse horário.", new
            {
                Conflitos = new[] { Reserva(Sp(2026, 11, 28, 8), Sp(2026, 11, 28, 12), operador: null) },
                MaquinasLivres = LivresDoTipo(Maquinas[1], Maquinas[2]),
                Manutencoes = Array.Empty<ManutencaoNaAgenda>(),
            })
            : Criada(pedido);
        var tela = Abrir();
        Preencher(tela);
        tela.Find("#descricao").Change("Peça B");
        Enviar(tela);
        tela.WaitForAssertion(() => Assert.Equal(["Reservar na Impressora FDM 2", "Reservar na Impressora FDM 3"], Botoes(tela)));
        Assert.Contains("A máquina já tem uma reserva ativa nesse horário.", Alerta(tela));

        tela.FindAll(".painel-reserva .alerta button").First(b => b.TextContent == "Reservar na Impressora FDM 3").Click();

        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeReserva().Length));
        var primeiro = Corpo(PedidosDeReserva()[0]);
        var segundo = Corpo(PedidosDeReserva()[1]);
        Assert.Equal(Fdm1, primeiro.GetProperty("equipamentoId").GetGuid());
        Assert.Equal(Fdm3, segundo.GetProperty("equipamentoId").GetGuid());
        // O mesmo pedido, só com outra máquina.
        Assert.Equal(primeiro.GetProperty("inicio").GetString(), segundo.GetProperty("inicio").GetString());
        Assert.Equal(primeiro.GetProperty("fim").GetString(), segundo.GetProperty("fim").GetString());
        Assert.Equal("Peça B", segundo.GetProperty("descricao").GetString());
        // Deu certo: abre a agenda da máquina livre, na semana da reserva.
        tela.WaitForAssertion(() => Assert.Equal($"/agenda?maquina={Fdm3}&semana=2026-11-23", Caminho));
        tela.WaitForAssertion(() => Assert.Equal($"/equipamentos/{Fdm3}/agenda", PedidosDeAgenda()[^1].Caminho));
        Assert.Contains("Reserva criada: Impressora FDM 3", tela.Find(".painel-reserva .alerta-sucesso").TextContent);
    }

    [Fact]
    public void O_409_do_botao_da_maquina_livre_fala_da_maquina_pedida_na_ultima_tentativa()
    {
        var chamada = 0;
        RespostaDoPost = _ => ++chamada == 1
            ? Problema(HttpStatusCode.Conflict, "A máquina já tem uma reserva ativa nesse horário.", new
            {
                Conflitos = Array.Empty<ReservaNaAgenda>(),
                MaquinasLivres = LivresDoTipo(Maquinas[1]),
                Manutencoes = Array.Empty<ManutencaoNaAgenda>(),
            })
            : Problema(HttpStatusCode.Conflict, "A máquina está em manutenção nesse horário.", new
            {
                Conflitos = Array.Empty<ReservaNaAgenda>(),
                MaquinasLivres = Array.Empty<EquipamentoResposta>(),
                Manutencoes = new[] { ManutencaoDas(10, 16, "Troca do bico") },
            });
        var tela = Abrir();
        Preencher(tela);
        Enviar(tela);
        tela.WaitForAssertion(() => Assert.Single(Botoes(tela)));

        tela.Find(".painel-reserva .alerta button").Click();

        tela.WaitForAssertion(() => Assert.Contains("A Impressora FDM 2 está em manutenção das 10:00 às 16:00", Alerta(tela)));
        Assert.Equal(Fdm2, Corpo(PedidosDeReserva()[1]).GetProperty("equipamentoId").GetGuid());
    }

    private HttpResponseMessage ConflitoComPessoais(bool comDemanda = false, bool comManutencao = false, string detalhe = "A máquina já tem uma reserva ativa nesse horário.", EquipamentoResposta[]? livres = null) =>
        Problema(HttpStatusCode.Conflict, detalhe, new
        {
            Conflitos = new[]
            {
                Reserva(Sp(2026, 11, 30, 9), Sp(2026, 11, 30, 11), operador: "Ana Aluna"),
                Reserva(Sp(2026, 11, 30, 11), Sp(2026, 11, 30, 12), comDemanda ? FinalidadeDaReserva.DemandaDoParque : FinalidadeDaReserva.ProjetoPessoal, operador: "Davi Aluno"),
            },
            MaquinasLivres = livres ?? [],
            Manutencoes = comManutencao ? new[] { ManutencaoDas(10, 12, "Troca do bico", 30) } : [],
        });

    private IRenderedComponent<AgendaPage> EquipeNaDemandaComConflito(Func<HttpResponseMessage> primeira, Func<PedidoRegistrado, HttpResponseMessage>? depois = null)
    {
        var chamada = 0;
        RespostaDoPost = pedido => ++chamada == 1 ? primeira() : (depois ?? Criada)(pedido);
        var tela = Abrir(Papel.Equipe);
        Preencher(tela, "2026-11-30T09:00", "2026-11-30T12:00");
        tela.Find("#finalidade").Change("DemandaDoParque");
        tela.Find("#solicitante").Change("Prof. Dias");
        Enviar(tela);
        return tela;
    }

    [Fact]
    public void Na_demanda_da_Equipe_so_com_pessoais_lista_quem_reservou_e_reenvia_com_o_motivo()
    {
        var tela = EquipeNaDemandaComConflito(() => ConflitoComPessoais());
        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll("#motivo")));

        var itens = tela.FindAll(".conflitos li").Select(li => li.TextContent).ToList();
        Assert.Equal(["Seg 30/11, 09:00–11:00 · Ana Aluna", "Seg 30/11, 11:00–12:00 · Davi Aluno"], itens);
        Assert.Equal("Motivo da desmarcação", tela.Find("label[for=motivo]").TextContent);

        tela.Find("#motivo").Change("Demanda urgente do parque");
        tela.FindAll("button").First(b => b.TextContent == "Desmarcar e reservar").Click();

        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeReserva().Length));
        var primeiro = Corpo(PedidosDeReserva()[0]);
        var reenvio = Corpo(PedidosDeReserva()[1]);
        Assert.False(primeiro.TryGetProperty("motivoDesmarcacao", out var antes) && antes.ValueKind != JsonValueKind.Null);
        Assert.Equal("Demanda urgente do parque", reenvio.GetProperty("motivoDesmarcacao").GetString());
        Assert.Equal(primeiro.GetProperty("equipamentoId").GetGuid(), reenvio.GetProperty("equipamentoId").GetGuid());
        Assert.Equal(primeiro.GetProperty("inicio").GetString(), reenvio.GetProperty("inicio").GetString());
        Assert.Equal("DemandaDoParque", reenvio.GetProperty("finalidade").GetString());
        Assert.Equal("Prof. Dias", reenvio.GetProperty("solicitante").GetString());
        tela.WaitForAssertion(() => Assert.Contains("Reserva criada", tela.Find(".painel-reserva .alerta-sucesso").TextContent));
        Assert.Empty(tela.FindAll("#motivo"));
    }

    [Fact]
    public void Sem_o_motivo_o_Desmarcar_e_reservar_nao_envia_nada()
    {
        var tela = EquipeNaDemandaComConflito(() => ConflitoComPessoais());
        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll("#motivo")));

        tela.Find("#motivo").Change("   ");
        tela.FindAll("button").First(b => b.TextContent == "Desmarcar e reservar").Click();

        Assert.Contains("Informe o motivo da desmarcação.", tela.Find(".painel-reserva .alerta").TextContent);
        Assert.Single(PedidosDeReserva());
    }

    [Fact]
    public void Uma_recusa_das_travas_mostra_o_detail_e_as_maquinas_livres_e_mantem_o_motivo()
    {
        var tela = EquipeNaDemandaComConflito(
            () => ConflitoComPessoais(),
            _ => ConflitoComPessoais(
                detalhe: "Há outra máquina livre: reserve a Impressora FDM 3 em vez de desmarcar.", livres: [Maquinas[2]]));
        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll("#motivo")));
        tela.Find("#motivo").Change("Demanda urgente");
        tela.FindAll("button").First(b => b.TextContent == "Desmarcar e reservar").Click();

        tela.WaitForAssertion(() => Assert.Contains("Há outra máquina livre", Alerta(tela)));
        Assert.Contains("Reservar na Impressora FDM 3", Botoes(tela));
    }

    [Theory]
    [InlineData(true, false, Papel.Equipe)]   // há uma demanda do parque entre os conflitos
    [InlineData(false, true, Papel.Equipe)]   // há uma manutenção no intervalo
    [InlineData(false, false, Papel.Usuario)] // quem pede não é da Equipe
    public void O_campo_de_motivo_so_aparece_no_caso_da_desmarcacao(bool comDemanda, bool comManutencao, Papel papel)
    {
        RespostaDoPost = _ => ConflitoComPessoais(comDemanda, comManutencao);
        var tela = Abrir(papel);
        Preencher(tela, "2026-11-30T09:00", "2026-11-30T12:00");
        if (papel != Papel.Usuario)
        {
            tela.Find("#finalidade").Change("DemandaDoParque");
        }

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll(".painel-reserva .alerta")));
        Assert.Empty(tela.FindAll("#motivo"));
        Assert.DoesNotContain("Desmarcar e reservar", tela.Markup);
    }

    [Fact]
    public void Um_pedido_pessoal_da_Equipe_com_conflito_nao_pergunta_o_motivo()
    {
        RespostaDoPost = _ => ConflitoComPessoais();
        var tela = Abrir(Papel.Equipe);
        Preencher(tela, "2026-11-30T09:00", "2026-11-30T12:00");

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll(".painel-reserva .alerta")));
        Assert.Empty(tela.FindAll("#motivo"));
    }

    [Fact]
    public void O_409_da_restricao_do_banco_mostra_o_detail_e_recarrega_a_agenda()
    {
        // Sem nenhuma das três listas: foi o banco que recusou, e a agenda na tela estava velha.
        RespostaDoPost = _ => Problema(HttpStatusCode.Conflict, "A máquina já tem uma reserva ativa nesse horário.");
        var tela = Abrir();
        Preencher(tela);
        Assert.Single(PedidosDeAgenda());

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.Equal(2, PedidosDeAgenda().Length));
        Assert.Contains("A máquina já tem uma reserva ativa nesse horário.", Alerta(tela));
        Assert.Empty(Botoes(tela));
    }

    [Fact]
    public void O_409_de_agenda_com_listas_nao_recarrega_a_agenda()
    {
        RespostaDoPost = _ => ConflitoComPessoais();
        var tela = Abrir();
        Preencher(tela);

        Enviar(tela);

        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll(".painel-reserva .alerta")));
        Assert.Single(PedidosDeAgenda());
    }

    [Fact]
    public void Na_maquina_inativa_nao_ha_formulario_para_enviar()
    {
        var tela = Abrir(consulta: $"?maquina={ScannerInativo}");

        Assert.Empty(tela.FindAll("#inicio"));
        Assert.Empty(PedidosDeReserva());
    }
}
