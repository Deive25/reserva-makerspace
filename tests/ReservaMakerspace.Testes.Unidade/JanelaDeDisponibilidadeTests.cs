using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Testes.Unidade;

/// <summary>A janela de disponibilidade (plano do 1.12, decisões 3 e 4): as bordas e o fuso do parque.</summary>
public class JanelaDeDisponibilidadeTests
{
    // São Paulo está em UTC−3, sem horário de verão desde 2019. 2027-03-15 é uma segunda-feira.
    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    private static DateTimeOffset NoParque(int dia, int hora, int minuto = 0) =>
        new(2027, 3, dia, hora, minuto, 0, SaoPaulo);

    private static JanelaDeDisponibilidade SegQuaSex8as17() =>
        new([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], new TimeOnly(8, 0), new TimeOnly(17, 0));

    [Fact]
    public void Sem_dias_e_recusada()
    {
        Assert.Throws<ArgumentException>(() => new JanelaDeDisponibilidade([], new TimeOnly(8, 0), new TimeOnly(17, 0)));
    }

    [Fact]
    public void Dia_repetido_e_recusado()
    {
        Assert.Throws<ArgumentException>(() =>
            new JanelaDeDisponibilidade([DayOfWeek.Monday, DayOfWeek.Monday], new TimeOnly(8, 0), new TimeOnly(17, 0)));
    }

    [Theory]
    [InlineData(17, 0, 8, 0)]
    [InlineData(8, 0, 8, 0)]
    public void Abrir_igual_ou_depois_de_fechar_e_recusado(int horaAbre, int minutoAbre, int horaFecha, int minutoFecha)
    {
        Assert.Throws<ArgumentException>(() =>
            new JanelaDeDisponibilidade(
                [DayOfWeek.Monday], new TimeOnly(horaAbre, minutoAbre), new TimeOnly(horaFecha, minutoFecha)));
    }

    [Fact]
    public void Os_dias_ficam_em_ordem_qualquer_que_seja_a_ordem_do_pedido()
    {
        var janela = new JanelaDeDisponibilidade(
            [DayOfWeek.Friday, DayOfWeek.Sunday, DayOfWeek.Monday], new TimeOnly(8, 0), new TimeOnly(17, 0));

        Assert.Equal([DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Friday], janela.Dias);
    }

    [Fact]
    public void Comeca_exatamente_na_abertura_e_termina_exatamente_no_fechamento_cabe()
    {
        Assert.True(SegQuaSex8as17().Comporta(NoParque(15, 8), NoParque(15, 17)));
    }

    [Fact]
    public void Um_minuto_antes_da_abertura_nao_cabe()
    {
        Assert.False(SegQuaSex8as17().Comporta(NoParque(15, 7, 59), NoParque(15, 10)));
    }

    [Fact]
    public void Um_minuto_depois_do_fechamento_nao_cabe()
    {
        Assert.False(SegQuaSex8as17().Comporta(NoParque(15, 10), NoParque(15, 17, 1)));
    }

    [Fact]
    public void Dia_nao_marcado_nao_cabe()
    {
        // Terça-feira.
        Assert.False(SegQuaSex8as17().Comporta(NoParque(16, 9), NoParque(16, 10)));
    }

    [Fact]
    public void Reserva_que_atravessa_a_meia_noite_nao_cabe_nem_numa_janela_de_dia_inteiro()
    {
        var diaInteiro = new JanelaDeDisponibilidade(
            [DayOfWeek.Monday, DayOfWeek.Tuesday], TimeOnly.MinValue, new TimeOnly(23, 59));

        Assert.False(diaInteiro.Comporta(NoParque(15, 23), NoParque(16, 1)));
    }

    [Fact]
    public void Reserva_das_21h_as_23h_de_segunda_em_Sao_Paulo_enxerga_a_segunda_e_nao_a_terca_de_UTC()
    {
        // 21h–23h de segunda em São Paulo são 00h–02h de terça em UTC.
        var inicioEmUtc = new DateTimeOffset(2027, 3, 16, 0, 0, 0, TimeSpan.Zero);
        var fimEmUtc = new DateTimeOffset(2027, 3, 16, 2, 0, 0, TimeSpan.Zero);
        var soSegunda = new JanelaDeDisponibilidade([DayOfWeek.Monday], new TimeOnly(8, 0), new TimeOnly(23, 0));
        var soTerca = new JanelaDeDisponibilidade([DayOfWeek.Tuesday], new TimeOnly(0, 0), new TimeOnly(23, 0));

        Assert.True(soSegunda.Comporta(inicioEmUtc, fimEmUtc));
        Assert.False(soTerca.Comporta(inicioEmUtc, fimEmUtc));
    }

    [Fact]
    public void O_mesmo_instante_vale_em_qualquer_fuso_de_entrada()
    {
        var emUtc = new DateTimeOffset(2027, 3, 15, 11, 0, 0, TimeSpan.Zero);
        var cincoHoras = TimeSpan.FromHours(5);

        Assert.True(SegQuaSex8as17().Comporta(emUtc, emUtc.AddHours(2)));
        Assert.True(SegQuaSex8as17().Comporta(emUtc.ToOffset(cincoHoras), emUtc.AddHours(2).ToOffset(cincoHoras)));
    }

    [Theory]
    [InlineData(new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }, 8, 0, 17, 0, "seg, qua e sex, das 8h às 17h")]
    [InlineData(new[] { DayOfWeek.Saturday }, 9, 30, 12, 0, "sáb, das 9h30 às 12h")]
    [InlineData(new[] { DayOfWeek.Sunday, DayOfWeek.Monday }, 8, 0, 18, 5, "seg e dom, das 8h às 18h05")]
    public void Descrever_lista_os_dias_a_partir_da_segunda_e_as_horas(
        DayOfWeek[] dias, int horaAbre, int minutoAbre, int horaFecha, int minutoFecha, string esperado)
    {
        var janela = new JanelaDeDisponibilidade(dias, new TimeOnly(horaAbre, minutoAbre), new TimeOnly(horaFecha, minutoFecha));

        Assert.Equal(esperado, janela.Descrever());
    }

    private const DayOfWeek Seg = DayOfWeek.Monday;
    private const DayOfWeek Ter = DayOfWeek.Tuesday;
    private const DayOfWeek Qua = DayOfWeek.Wednesday;
    private const DayOfWeek Qui = DayOfWeek.Thursday;
    private const DayOfWeek Sex = DayOfWeek.Friday;
    private const DayOfWeek Sab = DayOfWeek.Saturday;
    private const DayOfWeek Dom = DayOfWeek.Sunday;

    public static TheoryData<DayOfWeek[], string> TextosDosDias => new()
    {
        { [Seg], "seg" },
        { [Seg, Ter], "seg e ter" },
        { [Seg, Qua], "seg e qua" },
        { [Seg, Ter, Qua], "seg–qua" },
        { [Seg, Ter, Qua, Qui, Sex], "seg–sex" },
        { [Sex, Seg, Qua, Ter, Qui], "seg–sex" }, // a ordem de entrada não importa
        { [Seg, Qua, Sex], "seg, qua e sex" },
        { [Seg, Ter, Qui], "seg, ter e qui" },
        { [Sab, Dom], "sáb e dom" },
        { [Sex, Sab, Dom], "sex–dom" }, // o domingo fecha a semana
        { [Dom, Seg, Ter], "seg, ter e dom" }, // o domingo da outra ponta não é dia seguido
        { [Seg, Ter, Qua, Qui, Sex, Sab], "seg–sáb" },
        { [Seg, Ter, Qua, Qui, Sex, Sab, Dom], "todos os dias" },
    };

    [Theory]
    [MemberData(nameof(TextosDosDias))]
    public void TextoDosDias_ordena_a_semana_e_so_vira_intervalo_com_tres_ou_mais_seguidos(DayOfWeek[] dias, string esperado) =>
        Assert.Equal(esperado, JanelaDeDisponibilidade.TextoDosDias(dias));

    [Theory]
    [InlineData(8, 0, "8h")]
    [InlineData(18, 0, "18h")]
    [InlineData(17, 30, "17h30")]
    [InlineData(9, 5, "9h05")]
    [InlineData(0, 0, "0h")]
    public void TextoDaHora_sem_zero_a_esquerda_e_com_minutos_so_quando_ha(int hora, int minuto, string esperado) =>
        Assert.Equal(esperado, JanelaDeDisponibilidade.TextoDaHora(new TimeOnly(hora, minuto)));

    [Fact]
    public void Descrever_usa_o_intervalo_quando_os_dias_sao_seguidos()
    {
        var janela = new JanelaDeDisponibilidade([Seg, Ter, Qua, Qui, Sex], new TimeOnly(8, 0), new TimeOnly(18, 0));

        Assert.Equal("seg–sex, das 8h às 18h", janela.Descrever());
    }
}
