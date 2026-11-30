using Microsoft.Extensions.Time.Testing;
using ReservaMakerspace.Web.Tempo;

namespace ReservaMakerspace.Testes.Web.Tempo;

/// <summary>
/// O fuso de São Paulo e a semana (plano do 1.8, decisão 6; item 4 do Foco). Os instantes são escritos com o
/// deslocamento à vista, então nenhum teste depende do fuso da máquina.
/// </summary>
public class HorariosTests
{
    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    private static readonly DateOnly SegundaDaSemana = new(2026, 11, 23);

    // Sexta, 27/11/2026, 17:40 em São Paulo.
    private static readonly DateTimeOffset SextaAoFimDaTarde = Sp(2026, 11, 27, 17, 40);

    private static DateTimeOffset Sp(int ano, int mes, int dia, int hora = 0, int minuto = 0) =>
        new(ano, mes, dia, hora, minuto, 0, SaoPaulo);

    private static Horarios ComAgora(DateTimeOffset agora) => new(new FakeTimeProvider(agora));

    [Fact]
    public void A_semana_da_sexta_pede_de_segunda_03h_UTC_a_segunda_seguinte_03h_UTC()
    {
        var horarios = ComAgora(SextaAoFimDaTarde);

        var segunda = Horarios.SegundaDa(horarios.Hoje);
        var janela = Horarios.Janela(segunda);

        Assert.Equal(new DateOnly(2026, 11, 23), segunda);
        Assert.Equal(new DateTimeOffset(2026, 11, 23, 3, 0, 0, TimeSpan.Zero), janela.De);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 3, 0, 0, TimeSpan.Zero), janela.Ate);
        Assert.Equal(TimeSpan.Zero, janela.De.Offset);
        Assert.Equal(TimeSpan.Zero, janela.Ate.Offset);
    }

    [Fact]
    public void O_inicio_da_semana_atual_e_segunda_00h_em_Sao_Paulo()
    {
        var inicio = ComAgora(SextaAoFimDaTarde).InicioDaSemanaAtual();

        Assert.Equal(Sp(2026, 11, 23), inicio);
        Assert.Equal(SaoPaulo, inicio.Offset);
    }

    [Theory]
    [InlineData(2026, 11, 23, 0, 0, 23)] // segunda 00:00 em SP
    [InlineData(2026, 11, 22, 23, 59, 16)] // domingo 23:59 em SP ainda é a semana anterior
    [InlineData(2026, 11, 29, 23, 59, 23)] // domingo 23:59 em SP
    [InlineData(2026, 11, 30, 0, 0, 30)] // segunda seguinte 00:00 em SP
    public void O_inicio_da_semana_respeita_a_meia_noite_de_Sao_Paulo(
        int ano, int mes, int dia, int hora, int minuto, int diaDaSegunda)
    {
        var inicio = Horarios.InicioDaSemana(Sp(ano, mes, dia, hora, minuto));
        var segunda = Horarios.SegundaDa(new DateOnly(ano, mes, dia));

        Assert.Equal(diaDaSegunda, segunda.Day);
        Assert.Equal(Sp(segunda.Year, segunda.Month, segunda.Day), inicio);
    }

    [Fact]
    public void Um_instante_em_UTC_ja_na_segunda_mas_ainda_no_domingo_de_Sao_Paulo_fica_na_semana_anterior()
    {
        // 2026-11-30T02:00Z é domingo 23:00 em São Paulo.
        var instante = new DateTimeOffset(2026, 11, 30, 2, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 11, 29), Horarios.DiaDe(instante));
        Assert.Equal(Sp(2026, 11, 23), Horarios.InicioDaSemana(instante));
    }

    [Fact]
    public void Hoje_e_o_dia_de_Sao_Paulo_mesmo_quando_o_UTC_ja_virou()
    {
        // 2026-11-28T02:00Z é sexta 23:00 em São Paulo.
        var horarios = ComAgora(new DateTimeOffset(2026, 11, 28, 2, 0, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2026, 11, 27), horarios.Hoje);
        Assert.Equal(Sp(2026, 11, 27, 23), horarios.Agora);
    }

    [Fact]
    public void Converte_UTC_para_Sao_Paulo_e_o_horario_digitado_de_volta_para_UTC()
    {
        var utc = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

        var local = Horarios.ParaSaoPaulo(utc);
        var digitado = Horarios.DeSaoPaulo(new DateTime(2026, 11, 28, 9, 0, 0, DateTimeKind.Unspecified));

        Assert.Equal(SaoPaulo, local.Offset);
        Assert.Equal(9, local.Hour);
        Assert.Equal(SaoPaulo, digitado.Offset);
        Assert.Equal(utc, digitado);
    }

    [Fact]
    public void O_horario_digitado_ignora_o_Kind_e_nao_depende_do_fuso_da_maquina()
    {
        var comoUtc = Horarios.DeSaoPaulo(new DateTime(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc));
        var comoLocal = Horarios.DeSaoPaulo(new DateTime(2026, 11, 28, 9, 0, 0, DateTimeKind.Local));

        Assert.Equal(comoUtc, comoLocal);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero), comoUtc);
    }

    // ---- Corte por dia ----

    [Fact]
    public void Um_intervalo_dentro_de_um_dia_vira_um_pedaco_inteiro()
    {
        var pedacos = Horarios.CortarPorDia(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), SegundaDaSemana);

        var pedaco = Assert.Single(pedacos);
        Assert.Equal(new DateOnly(2026, 11, 28), pedaco.Dia);
        Assert.Equal(Sp(2026, 11, 28, 9), pedaco.Inicio);
        Assert.Equal(Sp(2026, 11, 28, 13), pedaco.Fim);
        Assert.False(pedaco.ContinuaDoAntes);
        Assert.False(pedaco.ContinuaDepois);
    }

    [Fact]
    public void Das_22h_as_2h_vira_dois_pedacos_um_em_cada_dia()
    {
        var pedacos = Horarios.CortarPorDia(Sp(2026, 11, 27, 22), Sp(2026, 11, 28, 2), SegundaDaSemana);

        Assert.Equal(2, pedacos.Count);
        Assert.Equal(new DateOnly(2026, 11, 27), pedacos[0].Dia);
        Assert.Equal(Sp(2026, 11, 27, 22), pedacos[0].Inicio);
        Assert.Equal(Sp(2026, 11, 28, 0), pedacos[0].Fim);
        Assert.False(pedacos[0].ContinuaDoAntes);
        Assert.True(pedacos[0].ContinuaDepois);
        Assert.Equal(new DateOnly(2026, 11, 28), pedacos[1].Dia);
        Assert.Equal(Sp(2026, 11, 28, 0), pedacos[1].Inicio);
        Assert.Equal(Sp(2026, 11, 28, 2), pedacos[1].Fim);
        Assert.True(pedacos[1].ContinuaDoAntes);
        Assert.False(pedacos[1].ContinuaDepois);
    }

    [Fact]
    public void O_que_comecou_no_domingo_anterior_sai_cortado_na_segunda_00h()
    {
        // Domingo 22/11, 22:00, até segunda 23/11, 03:00.
        var pedacos = Horarios.CortarPorDia(Sp(2026, 11, 22, 22), Sp(2026, 11, 23, 3), SegundaDaSemana);

        var pedaco = Assert.Single(pedacos);
        Assert.Equal(new DateOnly(2026, 11, 23), pedaco.Dia);
        Assert.Equal(Sp(2026, 11, 23, 0), pedaco.Inicio);
        Assert.Equal(Sp(2026, 11, 23, 3), pedaco.Fim);
        Assert.True(pedaco.ContinuaDoAntes);
        Assert.False(pedaco.ContinuaDepois);
    }

    [Fact]
    public void O_que_acaba_depois_do_domingo_sai_cortado_no_fim_do_domingo()
    {
        // Domingo 29/11, 22:00, até segunda 30/11, 03:00.
        var pedacos = Horarios.CortarPorDia(Sp(2026, 11, 29, 22), Sp(2026, 11, 30, 3), SegundaDaSemana);

        var pedaco = Assert.Single(pedacos);
        Assert.Equal(new DateOnly(2026, 11, 29), pedaco.Dia);
        Assert.Equal(Sp(2026, 11, 29, 22), pedaco.Inicio);
        Assert.Equal(Sp(2026, 11, 30, 0), pedaco.Fim);
        Assert.False(pedaco.ContinuaDoAntes);
        Assert.True(pedaco.ContinuaDepois);
    }

    [Fact]
    public void Domingo_das_23h_a_meia_noite_nao_cai_na_segunda_seguinte()
    {
        var inicio = Sp(2026, 11, 29, 23);
        var fim = Sp(2026, 11, 30, 0);

        // Na semana do domingo: um pedaço só, no domingo, que vai até 24:00.
        var naSemana = Horarios.CortarPorDia(inicio, fim, SegundaDaSemana);
        var pedaco = Assert.Single(naSemana);
        Assert.Equal(new DateOnly(2026, 11, 29), pedaco.Dia);
        Assert.Equal(fim, pedaco.Fim);
        Assert.False(pedaco.ContinuaDepois);

        // Na semana seguinte: nada (o fim é aberto, então a segunda 00:00 não recebe um pedaço vazio).
        Assert.Empty(Horarios.CortarPorDia(inicio, fim, new DateOnly(2026, 11, 30)));
    }

    [Fact]
    public void Um_intervalo_que_atravessa_a_semana_inteira_vira_sete_pedacos_cortados_nas_bordas()
    {
        var pedacos = Horarios.CortarPorDia(Sp(2026, 11, 20), Sp(2026, 12, 5), SegundaDaSemana);

        Assert.Equal(7, pedacos.Count);
        Assert.All(pedacos, p => Assert.Equal(TimeSpan.FromHours(24), p.Fim - p.Inicio));
        Assert.True(pedacos[0].ContinuaDoAntes);
        Assert.True(pedacos[6].ContinuaDepois);
    }

    [Fact]
    public void Intervalo_fora_da_semana_nao_gera_pedaco()
    {
        Assert.Empty(Horarios.CortarPorDia(Sp(2026, 11, 10, 9), Sp(2026, 11, 10, 12), SegundaDaSemana));
        Assert.Empty(Horarios.CortarPorDia(Sp(2026, 12, 10, 9), Sp(2026, 12, 10, 12), SegundaDaSemana));
    }

    [Fact]
    public void O_corte_aceita_instantes_em_UTC_e_devolve_em_Sao_Paulo()
    {
        // 2026-11-28T01:00Z a 05:00Z é sexta 22:00 a sábado 02:00 em São Paulo.
        var pedacos = Horarios.CortarPorDia(
            new DateTimeOffset(2026, 11, 28, 1, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 11, 28, 5, 0, 0, TimeSpan.Zero),
            SegundaDaSemana);

        Assert.Equal([new DateOnly(2026, 11, 27), new DateOnly(2026, 11, 28)], pedacos.Select(p => p.Dia));
        Assert.All(pedacos, p => Assert.Equal(SaoPaulo, p.Inicio.Offset));
    }
}
