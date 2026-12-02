using System.Net;
using Bunit;
using AngleSharp.Dom;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Contratos.Treinamentos;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// O painel inicial (itens 1 a 5 do Foco do plano do 1.10, decisão 6). O relógio é terça, 1 de dezembro de 2026, 10:00 em
/// São Paulo; a API falsa responde as quatro rotas do painel e conta quem pediu o quê.
/// </summary>
public class InicioTests : ContextoDoWeb
{
    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);
    private static readonly DateTimeOffset Agora = Sp(2026, 12, 1, 10);

    private static readonly Guid TipoLaser = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid TipoFdm = Guid.Parse("11111111-0000-0000-0000-000000000002");
    private static readonly Guid TipoResina = Guid.Parse("11111111-0000-0000-0000-000000000003");

    private const string NaoCarregou = "Não foi possível carregar.";

    public InicioTests()
    {
        Relogio.SetUtcNow(Agora);
        Api.Responder = Responder;
    }

    private List<ReservaResposta> Minhas { get; } = [];

    private List<TreinamentoResposta> Treinamentos { get; } = [];

    private List<ReservaResposta> DoParque { get; } = [];

    private List<EquipamentoResposta> Maquinas { get; } = [];

    /// <summary>Rota (por exemplo "/me/reservas") para o status que a API devolve no lugar da lista.</summary>
    private Dictionary<string, HttpStatusCode> Falhas { get; } = [];

    private static DateTimeOffset Sp(int ano, int mes, int dia, int hora = 0, int minuto = 0) =>
        new(ano, mes, dia, hora, minuto, 0, SaoPaulo);

    private Task<HttpResponseMessage> Responder(PedidoRegistrado pedido)
    {
        if (Falhas.TryGetValue(pedido.Caminho, out var status))
        {
            return Task.FromResult(ManipuladorFalso.Json(status, new { title = "Erro" }));
        }

        object? corpo = pedido.Caminho switch
        {
            "/me/reservas" => Minhas,
            "/me/treinamentos" => Treinamentos,
            "/reservas" => DoParque,
            "/equipamentos" => Maquinas,
            _ => null,
        };
        return Task.FromResult(
            corpo is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : ManipuladorFalso.Json(HttpStatusCode.OK, corpo));
    }

    private static ReservaResposta Reserva(
        DateTimeOffset inicio,
        DateTimeOffset fim,
        string maquina = "Impressora FDM 1",
        string operador = "Ana Aluna",
        FinalidadeDaReserva finalidade = FinalidadeDaReserva.ProjetoPessoal,
        string? solicitante = null,
        SituacaoDaReserva situacao = SituacaoDaReserva.Ativa) =>
        new(
            Guid.NewGuid(), Guid.NewGuid(), maquina, "Impressora FDM", Guid.NewGuid(), operador, inicio, fim, finalidade,
            solicitante, null, situacao, Agora.AddDays(-5), null, null, null);

    private static TreinamentoResposta Treinamento(
        string tipo,
        Guid tipoId,
        DateTimeOffset validoAte,
        SituacaoDoTreinamento situacao = SituacaoDoTreinamento.Valido,
        DateTimeOffset? revogadoEm = null) =>
        new(
            Guid.NewGuid(), Guid.NewGuid(), "Ana Aluna", tipoId, tipo, validoAte.AddMonths(-12), validoAte, situacao,
            "Beto Equipe", revogadoEm, revogadoEm is null ? null : "Beto Equipe", revogadoEm is null ? null : "Motivo");

    private static EquipamentoResposta Maquina(string nome, bool ativa = true) =>
        new(Guid.NewGuid(), nome, TipoFdm, "Impressora FDM", ativa, Dominio.Papel.Usuario, null);

    private IRenderedComponent<Inicio> Abrir(Papel papel = Papel.Usuario, string nome = "Carla Coordenadora")
    {
        ComSessao(NovaResposta(papel, nome, Agora.AddHours(1)));
        var tela = Render<Inicio>();
        tela.WaitForAssertion(() =>
        {
            Assert.NotEmpty(tela.FindAll("h1"));
            Assert.Empty(tela.FindAll(".carregando"));
        });
        return tela;
    }

    private static IElement Quadro(IRenderedComponent<Inicio> tela, string titulo) =>
        tela.FindAll("section.quadro").Single(q => q.QuerySelector("h2")!.TextContent == titulo);

    private static List<string> Titulos(IRenderedComponent<Inicio> tela) =>
        [.. tela.FindAll("section.quadro h2").Select(h => h.TextContent)];

    private static string[] Rotas(ManipuladorFalso api) =>
        [.. api.Pedidos.Select(p => $"{p.Metodo} {p.Caminho}").Order()];

    // ---- Cabeçalho ----

    [Fact]
    public void O_titulo_e_o_primeiro_nome_e_a_data_sai_por_extenso_em_Sao_Paulo()
    {
        var tela = Abrir(nome: "Carla Coordenadora");

        Assert.Equal("Olá, Carla", tela.Find("h1").TextContent);
        Assert.Equal("Terça, 1 de dezembro. Os horários são de São Paulo.", tela.Find(".subtitulo").TextContent);
    }

    [Fact]
    public void A_data_segue_o_relogio_na_virada_do_dia_de_Sao_Paulo()
    {
        // 02:30 UTC de 2 de dezembro ainda é 23:30 de terça em São Paulo.
        Relogio.SetUtcNow(new DateTimeOffset(2026, 12, 2, 2, 30, 0, TimeSpan.Zero));

        var tela = Abrir();

        Assert.Equal("Terça, 1 de dezembro. Os horários são de São Paulo.", tela.Find(".subtitulo").TextContent);
    }

    [Fact]
    public void O_botao_Reservar_uma_maquina_abre_a_agenda()
    {
        var tela = Abrir();

        var botao = tela.Find("a.botao");
        Assert.Equal("Reservar uma máquina", botao.TextContent);
        Assert.Equal("agenda", botao.GetAttribute("href"));
    }

    // ---- Por papel (item 1) ----

    [Fact]
    public void O_usuario_ve_dois_quadros_e_a_API_nao_recebe_pedido_de_reservas_nem_de_equipamentos()
    {
        var tela = Abrir(Papel.Usuario);

        Assert.Equal(["Suas próximas reservas", "Seus treinamentos"], Titulos(tela));
        Assert.Equal(["GET /me/reservas", "GET /me/treinamentos"], Rotas(Api));
        Assert.All(Api.Pedidos, p => Assert.Equal("Bearer token-de-teste", p.Autorizacao));
        Assert.DoesNotContain("Gerenciar", tela.Markup);
    }

    [Fact]
    public void A_equipe_ve_os_quatro_quadros_sem_o_link_Gerenciar()
    {
        var tela = Abrir(Papel.Equipe);

        Assert.Equal(["Suas próximas reservas", "Seus treinamentos", "Hoje no parque", "Máquinas"], Titulos(tela));
        Assert.Equal(["GET /equipamentos", "GET /me/reservas", "GET /me/treinamentos", "GET /reservas"], Rotas(Api));
        Assert.Empty(Quadro(tela, "Máquinas").QuerySelectorAll("a"));
        Assert.DoesNotContain("Gerenciar", tela.Markup);
    }

    [Fact]
    public void A_coordenacao_ve_os_quatro_quadros_com_o_link_Gerenciar_para_as_maquinas()
    {
        var tela = Abrir(Papel.Coordenacao);

        Assert.Equal(["Suas próximas reservas", "Seus treinamentos", "Hoje no parque", "Máquinas"], Titulos(tela));
        var gerenciar = Assert.Single(Quadro(tela, "Máquinas").QuerySelectorAll("a"));
        Assert.Equal("Gerenciar", gerenciar.TextContent);
        Assert.Equal("maquinas", gerenciar.GetAttribute("href"));
    }

    // ---- Próximas reservas (item 2) ----

    [Fact]
    public void As_proximas_mostram_so_as_ativas_que_nao_acabaram_em_ordem_de_inicio_e_no_maximo_tres()
    {
        Minhas.AddRange(
        [
            Reserva(Sp(2026, 12, 5, 9), Sp(2026, 12, 5, 11), "Quinta"),
            Reserva(Sp(2026, 12, 2, 10), Sp(2026, 12, 2, 11), "Primeira"),
            Reserva(Sp(2026, 12, 1, 8), Sp(2026, 12, 1, 10), "Fim igual ao agora"),
            Reserva(Sp(2026, 12, 3, 10), Sp(2026, 12, 3, 12), "Cancelada", situacao: SituacaoDaReserva.CanceladaPeloDono),
            Reserva(Sp(2026, 12, 4, 14), Sp(2026, 12, 4, 16), "Terceira"),
            Reserva(Sp(2026, 12, 3, 9), Sp(2026, 12, 3, 10), "Segunda"),
            Reserva(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 11), "Antiga"),
        ]);

        var tela = Abrir();

        var linhas = Quadro(tela, "Suas próximas reservas").QuerySelectorAll(".linha");
        Assert.Equal(
            ["Primeira", "Segunda", "Terceira"], linhas.Select(l => l.QuerySelector(".oque")!.FirstChild!.TextContent));
        Assert.Equal(["Qua 2/12", "Qui 3/12", "Sex 4/12"], linhas.Select(l => l.QuerySelector(".quando strong")!.TextContent));
    }

    [Fact]
    public void Cada_proxima_mostra_o_dia_o_horario_a_maquina_a_finalidade_e_a_etiqueta()
    {
        Minhas.Add(Reserva(Sp(2026, 12, 2, 10), Sp(2026, 12, 2, 11), "Cortadora a laser"));

        var tela = Abrir();

        var linha = Assert.Single(Quadro(tela, "Suas próximas reservas").QuerySelectorAll(".linha"));
        Assert.Equal("Qua 2/12", linha.QuerySelector(".quando strong")!.TextContent);
        Assert.Equal("10:00–11:00", linha.QuerySelector(".quando .hora")!.TextContent);
        Assert.Equal("Cortadora a laser", linha.QuerySelector(".oque")!.FirstChild!.TextContent);
        Assert.Equal("Projeto pessoal", linha.QuerySelector(".oque small")!.TextContent);
        Assert.Equal("Ativa", linha.QuerySelector(".selo")!.TextContent);
    }

    [Fact]
    public void A_reserva_em_andamento_mostra_Em_andamento()
    {
        Minhas.Add(Reserva(Sp(2026, 12, 1, 9), Sp(2026, 12, 1, 12)));

        var tela = Abrir();

        var linha = Assert.Single(Quadro(tela, "Suas próximas reservas").QuerySelectorAll(".linha"));
        Assert.Equal("Em andamento", linha.QuerySelector(".selo")!.TextContent);
    }

    [Fact]
    public void O_quadro_tem_o_link_para_Minhas_reservas()
    {
        Minhas.Add(Reserva(Sp(2026, 12, 2, 10), Sp(2026, 12, 2, 11)));

        var tela = Abrir();

        var link = Quadro(tela, "Suas próximas reservas").QuerySelector("a.mais")!;
        Assert.Equal("Minhas reservas", link.TextContent);
        Assert.Equal("minhas-reservas", link.GetAttribute("href"));
    }

    [Fact]
    public void Sem_reservas_proximas_mostra_a_frase_e_o_link_para_a_agenda()
    {
        Minhas.Add(Reserva(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 11)));

        var tela = Abrir();

        var quadro = Quadro(tela, "Suas próximas reservas");
        Assert.Empty(quadro.QuerySelectorAll(".linha"));
        Assert.Equal("Nenhuma reserva próxima.", quadro.QuerySelector(".sem-itens")!.TextContent);
        var link = quadro.QuerySelectorAll("a").Single(a => a.GetAttribute("href") == "agenda");
        Assert.Equal("Ver a agenda", link.TextContent);
    }

    // ---- Treinamentos (item 3) ----

    [Fact]
    public void Os_treinamentos_mostram_uma_linha_por_tipo_com_a_data_e_a_etiqueta()
    {
        Treinamentos.AddRange(
        [
            Treinamento("Cortadora a laser", TipoLaser, Sp(2027, 9, 14, 12)),
            Treinamento("Impressora 3D FDM", TipoFdm, Sp(2026, 12, 13, 12)),
            Treinamento("Impressora 3D de resina", TipoResina, Sp(2026, 10, 2, 12), SituacaoDoTreinamento.Vencido),
        ]);

        var tela = Abrir();

        var linhas = Quadro(tela, "Seus treinamentos").QuerySelectorAll(".linha").ToList();
        Assert.Equal(
            ["Cortadora a laser", "Impressora 3D de resina", "Impressora 3D FDM"],
            linhas.Select(l => l.QuerySelector(".oque")!.FirstChild!.TextContent));
        Assert.Equal(
            ["Válido até 14/09/2027", "Vencido em 02/10/2026", "Vence em 12 dias, em 13/12/2026"],
            linhas.Select(l => l.QuerySelector(".oque small")!.TextContent));
        Assert.Equal(["Válido", "Vencido", "Vence em breve"], linhas.Select(l => l.QuerySelector(".selo")!.TextContent));
        Assert.Equal(["Vence em breve"], linhas.Select(l => l.QuerySelector(".selo")!).Where(s => s.ClassList.Contains("selo-aviso")).Select(s => s.TextContent));
    }

    [Fact]
    public void O_treinamento_renovado_esconde_o_antigo_do_mesmo_tipo()
    {
        Treinamentos.AddRange(
        [
            Treinamento("Impressora 3D FDM", TipoFdm, Sp(2026, 12, 13, 12)),
            Treinamento("Impressora 3D FDM", TipoFdm, Sp(2027, 11, 20, 12)),
        ]);

        var tela = Abrir();

        var linha = Assert.Single(Quadro(tela, "Seus treinamentos").QuerySelectorAll(".linha"));
        Assert.Equal("Válido até 20/11/2027", linha.QuerySelector(".oque small")!.TextContent);
    }

    [Theory]
    [InlineData(30, "Vence em 30 dias, em 31/12/2026", "Vence em breve")]
    [InlineData(31, "Válido até 01/01/2027", "Válido")]
    [InlineData(1, "Vence amanhã, em 02/12/2026", "Vence em breve")]
    [InlineData(0, "Vence hoje, em 01/12/2026", "Vence em breve")]
    public void A_borda_dos_30_dias_e_os_textos_de_hoje_e_amanha(int dias, string texto, string etiqueta)
    {
        Treinamentos.Add(Treinamento("Impressora 3D FDM", TipoFdm, Sp(2026, 12, 1, 18).AddDays(dias)));

        var tela = Abrir();

        var linha = Assert.Single(Quadro(tela, "Seus treinamentos").QuerySelectorAll(".linha"));
        Assert.Equal(texto, linha.QuerySelector(".oque small")!.TextContent);
        Assert.Equal(etiqueta, linha.QuerySelector(".selo")!.TextContent);
    }

    [Fact]
    public void Revogado_mostra_a_data_da_revogacao_em_Sao_Paulo()
    {
        Treinamentos.Add(Treinamento(
            "Cortadora a laser", TipoLaser, Sp(2027, 3, 1), SituacaoDoTreinamento.Revogado,
            revogadoEm: new DateTimeOffset(2026, 11, 29, 2, 30, 0, TimeSpan.Zero)));

        var tela = Abrir();

        var linha = Assert.Single(Quadro(tela, "Seus treinamentos").QuerySelectorAll(".linha"));
        Assert.Equal("Revogado em 28/11/2026", linha.QuerySelector(".oque small")!.TextContent);
        Assert.Equal("Revogado", linha.QuerySelector(".selo")!.TextContent);
    }

    [Fact]
    public void Sem_treinamentos_explica_quem_registra()
    {
        var tela = Abrir();

        Assert.Equal(
            "Você ainda não tem treinamentos. A Equipe registra o seu depois do treinamento presencial.",
            Quadro(tela, "Seus treinamentos").QuerySelector(".sem-itens")!.TextContent);
    }

    // ---- Hoje no parque (item 4) ----

    [Fact]
    public void Hoje_no_parque_mostra_so_as_ativas_que_cruzam_o_dia_em_ordem_de_inicio()
    {
        DoParque.AddRange(
        [
            Reserva(Sp(2026, 12, 1, 14), Sp(2026, 12, 1, 18), "Tarde"),
            Reserva(Sp(2026, 12, 1, 9), Sp(2026, 12, 1, 13), "Manhã"),
            Reserva(Sp(2026, 11, 30, 22), Sp(2026, 12, 1, 2), "Virada de ontem"),
            Reserva(Sp(2026, 12, 2, 0), Sp(2026, 12, 2, 2), "Começa amanhã 00:00"),
            Reserva(Sp(2026, 11, 30, 22), Sp(2026, 12, 1, 0), "Acabou hoje 00:00"),
            Reserva(Sp(2026, 12, 1, 11), Sp(2026, 12, 1, 12), "Cancelada", situacao: SituacaoDaReserva.CanceladaPelaEquipe),
        ]);

        var tela = Abrir(Papel.Equipe);

        var linhas = Quadro(tela, "Hoje no parque").QuerySelectorAll(".linha").ToList();
        Assert.Equal(
            ["Virada de ontem", "Manhã", "Tarde"], linhas.Select(l => l.QuerySelector(".oque")!.FirstChild!.TextContent));
        Assert.Equal(
            ["22:00 – Ter 1/12 02:00", "09:00–13:00", "14:00–18:00"], linhas.Select(l => l.QuerySelector(".quando .hora")!.TextContent));
    }

    [Fact]
    public void Hoje_no_parque_mostra_o_operador_e_na_demanda_do_parque_o_solicitante()
    {
        DoParque.AddRange(
        [
            Reserva(Sp(2026, 12, 1, 9), Sp(2026, 12, 1, 13), "Impressora FDM 1", "Ana Aluna"),
            Reserva(
                Sp(2026, 12, 1, 14), Sp(2026, 12, 1, 18), "Cortadora a laser", "Beto Bolsista",
                FinalidadeDaReserva.DemandaDoParque, "Prof. Daniel"),
        ]);

        var tela = Abrir(Papel.Equipe);

        var linhas = Quadro(tela, "Hoje no parque").QuerySelectorAll(".linha").ToList();
        Assert.Equal(2, linhas.Count);
        Assert.Contains("Operador: Ana Aluna", linhas[0].TextContent);
        Assert.Contains("Projeto pessoal", linhas[0].TextContent);
        Assert.Contains("Operador: Beto Bolsista", linhas[1].TextContent);
        Assert.Contains("Demanda do parque (para Prof. Daniel)", linhas[1].TextContent);
        Assert.Equal("Demanda do parque", linhas[1].QuerySelector(".selo")!.TextContent);
    }

    [Fact]
    public void Hoje_no_parque_tem_o_link_para_Reservas_e_a_frase_quando_nao_ha_nenhuma()
    {
        var tela = Abrir(Papel.Equipe);

        var quadro = Quadro(tela, "Hoje no parque");
        Assert.Equal("Nenhuma reserva hoje.", quadro.QuerySelector(".sem-itens")!.TextContent);
        var link = quadro.QuerySelector("a.mais")!;
        Assert.Equal("Reservas", link.TextContent);
        Assert.Equal("reservas", link.GetAttribute("href"));
    }

    // ---- Máquinas ----

    [Fact]
    public void Maquinas_resume_quantas_aceitam_reservas_e_marca_as_inativas()
    {
        Maquinas.AddRange(
        [
            Maquina("Cortadora a laser"), Maquina("Impressora de resina"), Maquina("Impressora FDM 1"),
            Maquina("Impressora FDM 2"), Maquina("Impressora FDM 3"), Maquina("Scanner 3D", ativa: false),
        ]);

        var tela = Abrir(Papel.Equipe);

        var quadro = Quadro(tela, "Máquinas");
        Assert.Equal("5 de 6 aceitam reservas", quadro.QuerySelector(".resumo")!.TextContent);
        var nomes = quadro.QuerySelectorAll(".maquina-status").Select(m => m.TextContent.Trim()).ToList();
        Assert.Equal(6, nomes.Count);
        Assert.Contains("Cortadora a laser", nomes);
        Assert.Contains("Scanner 3D (inativa)", nomes);
        Assert.Single(nomes, n => n.Contains("inativa"));
    }

    // ---- Falha parcial (item 5) ----

    [Fact]
    public void Quando_um_pedido_falha_so_o_quadro_dele_mostra_o_erro_e_os_outros_aparecem()
    {
        Minhas.Add(Reserva(Sp(2026, 12, 2, 10), Sp(2026, 12, 2, 11), "Cortadora a laser"));
        Falhas["/me/treinamentos"] = HttpStatusCode.InternalServerError;

        var tela = Abrir();

        Assert.Equal(NaoCarregou, Quadro(tela, "Seus treinamentos").QuerySelector(".falha")!.TextContent);
        Assert.Single(Quadro(tela, "Suas próximas reservas").QuerySelectorAll(".linha"));
        Assert.Equal(1, tela.Markup.Split(NaoCarregou).Length - 1);
    }

    [Fact]
    public void Falha_de_rede_nas_reservas_do_parque_so_afeta_o_quadro_Hoje_no_parque()
    {
        Maquinas.Add(Maquina("Cortadora a laser"));
        Treinamentos.Add(Treinamento("Cortadora a laser", TipoLaser, Sp(2027, 9, 14, 12)));
        Api.Responder = pedido => pedido.Caminho == "/reservas"
            ? throw new HttpRequestException("sem rede")
            : Responder(pedido);

        var tela = Abrir(Papel.Equipe);

        Assert.Equal(NaoCarregou, Quadro(tela, "Hoje no parque").QuerySelector(".falha")!.TextContent);
        Assert.Equal("1 de 1 aceita reservas", Quadro(tela, "Máquinas").QuerySelector(".resumo")!.TextContent);
        Assert.Single(Quadro(tela, "Seus treinamentos").QuerySelectorAll(".linha"));
        Assert.Equal(1, tela.Markup.Split(NaoCarregou).Length - 1);
    }

    [Fact]
    public void Falha_nas_maquinas_nao_derruba_as_reservas_de_hoje()
    {
        DoParque.Add(Reserva(Sp(2026, 12, 1, 9), Sp(2026, 12, 1, 13)));
        Falhas["/equipamentos"] = HttpStatusCode.InternalServerError;

        var tela = Abrir(Papel.Coordenacao);

        Assert.Equal(NaoCarregou, Quadro(tela, "Máquinas").QuerySelector(".falha")!.TextContent);
        Assert.Single(Quadro(tela, "Hoje no parque").QuerySelectorAll(".linha"));
    }

    [Fact]
    public void Resposta_que_nao_e_uma_lista_conta_como_falha_do_quadro()
    {
        Api.Responder = _ => Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, new { nome = "isto não é uma lista" }));

        var tela = Abrir();

        Assert.Equal(2, tela.FindAll(".falha").Count);
        Assert.All(tela.FindAll(".falha"), f => Assert.Equal(NaoCarregou, f.TextContent));
    }
}
