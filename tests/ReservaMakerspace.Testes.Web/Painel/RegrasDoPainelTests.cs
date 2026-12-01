using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Contratos.Treinamentos;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Web.Painel;

namespace ReservaMakerspace.Testes.Web.Painel;

/// <summary>
/// As contas do painel inicial (itens 2, 3 e 4 do Foco do plano do 1.10). Os horários são escritos em São Paulo (-03:00) e
/// o "agora" é passado de fora: nenhum teste depende do relógio, do fuso ou da cultura da máquina.
/// </summary>
public class RegrasDoPainelTests
{
    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    // Terça, 1 de dezembro de 2026, 10:00 em São Paulo.
    private static readonly DateTimeOffset Agora = Sp(2026, 12, 1, 10);
    private static readonly DateOnly Hoje = new(2026, 12, 1);

    private static readonly Guid TipoLaser = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid TipoFdm = Guid.Parse("11111111-0000-0000-0000-000000000002");

    private static DateTimeOffset Sp(int ano, int mes, int dia, int hora = 0, int minuto = 0) =>
        new(ano, mes, dia, hora, minuto, 0, SaoPaulo);

    private static ReservaResposta Reserva(
        DateTimeOffset inicio, DateTimeOffset fim, SituacaoDaReserva situacao = SituacaoDaReserva.Ativa) =>
        new(
            Guid.NewGuid(), Guid.NewGuid(), "Impressora FDM 1", "Impressora FDM", Guid.NewGuid(), "Ana Aluna", inicio, fim,
            FinalidadeDaReserva.ProjetoPessoal, null, null, situacao, Agora.AddDays(-5), null, null, null);

    private static TreinamentoResposta Treinamento(
        DateTimeOffset validoAte,
        SituacaoDoTreinamento situacao = SituacaoDoTreinamento.Valido,
        Guid? tipoId = null,
        string tipoNome = "Impressora FDM",
        DateTimeOffset? realizadoEm = null,
        DateTimeOffset? revogadoEm = null) =>
        new(
            Guid.NewGuid(), Guid.NewGuid(), "Ana Aluna", tipoId ?? TipoFdm, tipoNome, realizadoEm ?? validoAte.AddMonths(-12),
            validoAte, situacao, "Beto Equipe", revogadoEm, revogadoEm is null ? null : "Beto Equipe", revogadoEm is null ? null : "Motivo");

    // ---- Próximas reservas (item 2) ----

    [Fact]
    public void As_proximas_deixam_de_fora_as_canceladas_e_as_que_acabaram()
    {
        var futura = Reserva(Sp(2026, 12, 2, 9), Sp(2026, 12, 2, 11));
        var acabou = Reserva(Sp(2026, 12, 1, 7), Sp(2026, 12, 1, 9));
        var cancelada = Reserva(Sp(2026, 12, 3, 9), Sp(2026, 12, 3, 11), SituacaoDaReserva.CanceladaPelaEquipe);

        var proximas = RegrasDoPainel.ProximasReservas([acabou, cancelada, futura], Agora);

        Assert.Equal([futura], proximas);
    }

    [Fact]
    public void A_reserva_que_acaba_exatamente_agora_ja_acabou_e_a_que_acaba_um_minuto_depois_ainda_vale()
    {
        var acabaAgora = Reserva(Sp(2026, 12, 1, 9), Agora);
        var acabaDepois = Reserva(Sp(2026, 12, 1, 9), Agora.AddMinutes(1));

        var proximas = RegrasDoPainel.ProximasReservas([acabaAgora, acabaDepois], Agora);

        Assert.Equal([acabaDepois], proximas);
    }

    [Fact]
    public void A_reserva_em_andamento_entra_e_a_ordem_e_pelo_inicio()
    {
        var emAndamento = Reserva(Sp(2026, 12, 1, 9), Sp(2026, 12, 1, 12));
        var amanha = Reserva(Sp(2026, 12, 2, 9), Sp(2026, 12, 2, 10));
        var hoje = Reserva(Sp(2026, 12, 1, 15), Sp(2026, 12, 1, 16));

        var proximas = RegrasDoPainel.ProximasReservas([amanha, hoje, emAndamento], Agora);

        Assert.Equal([emAndamento, hoje, amanha], proximas);
    }

    [Fact]
    public void So_as_tres_primeiras_aparecem()
    {
        var reservas = Enumerable.Range(2, 5).Select(dia => Reserva(Sp(2026, 12, dia, 9), Sp(2026, 12, dia, 10))).ToList();

        var proximas = RegrasDoPainel.ProximasReservas(reservas.AsEnumerable().Reverse(), Agora);

        Assert.Equal(reservas.Take(3), proximas);
    }

    // ---- Hoje no parque (item 4) ----

    [Fact]
    public void Hoje_inclui_a_que_comecou_ontem_as_22h_e_acaba_hoje()
    {
        var virada = Reserva(Sp(2026, 11, 30, 22), Sp(2026, 12, 1, 2));

        Assert.Equal([virada], RegrasDoPainel.ReservasDeHoje([virada], Hoje));
    }

    [Fact]
    public void Hoje_inclui_a_que_vai_ate_a_meia_noite_de_amanha()
    {
        var noite = Reserva(Sp(2026, 12, 1, 22), Sp(2026, 12, 2, 0));

        Assert.Equal([noite], RegrasDoPainel.ReservasDeHoje([noite], Hoje));
    }

    [Fact]
    public void Hoje_nao_inclui_a_que_comeca_amanha_as_00h()
    {
        var amanha = Reserva(Sp(2026, 12, 2, 0), Sp(2026, 12, 2, 2));

        Assert.Empty(RegrasDoPainel.ReservasDeHoje([amanha], Hoje));
    }

    [Fact]
    public void Hoje_nao_inclui_a_que_acabou_hoje_as_00h()
    {
        var ontem = Reserva(Sp(2026, 11, 30, 22), Sp(2026, 12, 1, 0));

        Assert.Empty(RegrasDoPainel.ReservasDeHoje([ontem], Hoje));
    }

    [Fact]
    public void Hoje_usa_o_dia_de_Sao_Paulo_e_nao_o_do_UTC()
    {
        // 02:30 UTC de 2 de dezembro é 23:30 de 1.º de dezembro em São Paulo: ainda é "hoje" para o parque.
        var utc = new DateTimeOffset(2026, 12, 2, 2, 30, 0, TimeSpan.Zero);
        var noite = Reserva(utc, utc.AddMinutes(20));
        // 03:00 UTC é 00:00 de 2 de dezembro em São Paulo: já é amanhã, embora ainda seja a mesma noite em UTC.
        var viradaUtc = new DateTimeOffset(2026, 12, 2, 3, 0, 0, TimeSpan.Zero);
        var amanha = Reserva(viradaUtc, viradaUtc.AddMinutes(20));

        Assert.Equal([noite], RegrasDoPainel.ReservasDeHoje([amanha, noite], Hoje));
    }

    [Fact]
    public void Hoje_deixa_de_fora_as_canceladas_e_ordena_pelo_inicio()
    {
        var tarde = Reserva(Sp(2026, 12, 1, 14), Sp(2026, 12, 1, 18));
        var cedo = Reserva(Sp(2026, 12, 1, 9), Sp(2026, 12, 1, 13));
        var cancelada = Reserva(Sp(2026, 12, 1, 10), Sp(2026, 12, 1, 11), SituacaoDaReserva.CanceladaPorManutencao);

        Assert.Equal([cedo, tarde], RegrasDoPainel.ReservasDeHoje([tarde, cancelada, cedo], Hoje));
    }

    // ---- Treinamentos (item 3) ----

    [Fact]
    public void Um_treinamento_por_tipo_o_mais_recente_esconde_o_antigo()
    {
        var antigo = Treinamento(Sp(2026, 12, 20), SituacaoDoTreinamento.Valido, TipoFdm, realizadoEm: Sp(2025, 12, 20));
        var renovado = Treinamento(Sp(2027, 12, 20), SituacaoDoTreinamento.Valido, TipoFdm, realizadoEm: Sp(2026, 11, 20));
        var laser = Treinamento(Sp(2027, 9, 14), SituacaoDoTreinamento.Valido, TipoLaser, "Cortadora a laser", Sp(2026, 9, 14));

        var linhas = RegrasDoPainel.MaisRecentePorTipo([antigo, renovado, laser]);

        // Em ordem alfabética do tipo: a cortadora antes da impressora.
        Assert.Equal([laser, renovado], linhas);
    }

    [Fact]
    public void No_empate_da_data_do_treinamento_vale_o_que_vence_mais_tarde()
    {
        var realizadoEm = Sp(2026, 11, 20);
        var venceAntes = Treinamento(Sp(2027, 5, 20), SituacaoDoTreinamento.Valido, TipoFdm, realizadoEm: realizadoEm);
        var venceDepois = Treinamento(Sp(2027, 11, 20), SituacaoDoTreinamento.Valido, TipoFdm, realizadoEm: realizadoEm);

        // A ordem de entrada não decide: nas duas ordens fica o que vence mais tarde.
        Assert.Equal([venceDepois], RegrasDoPainel.MaisRecentePorTipo([venceAntes, venceDepois]));
        Assert.Equal([venceDepois], RegrasDoPainel.MaisRecentePorTipo([venceDepois, venceAntes]));
    }

    [Fact]
    public void Com_exatamente_30_dias_para_vencer_aparece_Vence_em_breve()
    {
        var linha = RegrasDoPainel.Descrever(Treinamento(Sp(2026, 12, 31, 12)), Hoje);

        Assert.Equal("Vence em breve", linha.Etiqueta);
        Assert.Equal("Vence em 30 dias, em 31/12/2026", linha.Texto);
        Assert.Equal("selo-aviso", linha.ClasseDaEtiqueta);
    }

    [Fact]
    public void Com_31_dias_para_vencer_ainda_aparece_so_Valido()
    {
        var linha = RegrasDoPainel.Descrever(Treinamento(Sp(2027, 1, 1, 12)), Hoje);

        Assert.Equal("Válido", linha.Etiqueta);
        Assert.Equal("Válido até 01/01/2027", linha.Texto);
        Assert.Equal("selo-valido", linha.ClasseDaEtiqueta);
    }

    [Fact]
    public void Vence_hoje_e_Vence_amanha_tem_texto_proprio()
    {
        var hoje = RegrasDoPainel.Descrever(Treinamento(Sp(2026, 12, 1, 18)), Hoje);
        var amanha = RegrasDoPainel.Descrever(Treinamento(Sp(2026, 12, 2, 9)), Hoje);

        Assert.Equal("Vence hoje, em 01/12/2026", hoje.Texto);
        Assert.Equal("Vence amanhã, em 02/12/2026", amanha.Texto);
        Assert.Equal("Vence em breve", hoje.Etiqueta);
        Assert.Equal("Vence em breve", amanha.Etiqueta);
    }

    [Fact]
    public void Os_dias_se_contam_no_calendario_de_Sao_Paulo_na_virada_do_dia()
    {
        // 02:30 UTC de 2 de dezembro é 23:30 de 1.º de dezembro em São Paulo: vence hoje, não amanhã.
        var venceHoje = Treinamento(new DateTimeOffset(2026, 12, 2, 2, 30, 0, TimeSpan.Zero));
        // 03:30 UTC de 2 de dezembro é 00:30 de 2 de dezembro em São Paulo: vence amanhã.
        var venceAmanha = Treinamento(new DateTimeOffset(2026, 12, 2, 3, 30, 0, TimeSpan.Zero));

        Assert.Equal("Vence hoje, em 01/12/2026", RegrasDoPainel.Descrever(venceHoje, Hoje).Texto);
        Assert.Equal("Vence amanhã, em 02/12/2026", RegrasDoPainel.Descrever(venceAmanha, Hoje).Texto);
    }

    [Fact]
    public void Vencido_mostra_a_data_do_vencimento_em_Sao_Paulo()
    {
        // 01:00 UTC de 3 de outubro é 22:00 de 2 de outubro em São Paulo.
        var linha = RegrasDoPainel.Descrever(
            Treinamento(new DateTimeOffset(2026, 10, 3, 1, 0, 0, TimeSpan.Zero), SituacaoDoTreinamento.Vencido), Hoje);

        Assert.Equal("Vencido em 02/10/2026", linha.Texto);
        Assert.Equal("Vencido", linha.Etiqueta);
        Assert.Equal("selo-neutro", linha.ClasseDaEtiqueta);
    }

    [Fact]
    public void Revogado_mostra_a_data_da_revogacao_em_Sao_Paulo_e_nao_vira_aviso()
    {
        // Mesmo com o vencimento a poucos dias, o revogado continua revogado.
        var linha = RegrasDoPainel.Descrever(
            Treinamento(
                Sp(2026, 12, 5), SituacaoDoTreinamento.Revogado,
                revogadoEm: new DateTimeOffset(2026, 11, 29, 2, 0, 0, TimeSpan.Zero)),
            Hoje);

        Assert.Equal("Revogado em 28/11/2026", linha.Texto);
        Assert.Equal("Revogado", linha.Etiqueta);
        Assert.Equal("selo-erro", linha.ClasseDaEtiqueta);
    }

    // ---- Textos ----

    [Fact]
    public void O_horario_atravessando_a_meia_noite_mostra_o_dia_do_fim()
    {
        Assert.Equal("09:00–13:00", RegrasDoPainel.Horario(Reserva(Sp(2026, 12, 1, 9), Sp(2026, 12, 1, 13))));
        Assert.Equal("22:00–24:00", RegrasDoPainel.Horario(Reserva(Sp(2026, 12, 1, 22), Sp(2026, 12, 2, 0))));
        Assert.Equal("22:00 – Ter 1/12 02:00", RegrasDoPainel.Horario(Reserva(Sp(2026, 11, 30, 22), Sp(2026, 12, 1, 2))));
    }

    [Theory]
    [InlineData("Carla Coordenadora", "Carla")]
    [InlineData("  Beto   Bolsista ", "Beto")]
    [InlineData("Ana", "Ana")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void O_primeiro_nome_e_a_primeira_palavra(string? nome, string esperado)
    {
        Assert.Equal(esperado, RegrasDoPainel.PrimeiroNome(nome));
    }
}
