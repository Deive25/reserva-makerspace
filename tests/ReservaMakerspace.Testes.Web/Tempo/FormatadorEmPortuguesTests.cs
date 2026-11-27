using System.Globalization;
using ReservaMakerspace.Web.Tempo;

namespace ReservaMakerspace.Testes.Web.Tempo;

public class FormatadorEmPortuguesTests
{
    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    private static DateTimeOffset Sp(int ano, int mes, int dia, int hora = 0, int minuto = 0) =>
        new(ano, mes, dia, hora, minuto, 0, SaoPaulo);

    [Fact]
    public void Os_dias_da_semana_saem_abreviados_em_portugues()
    {
        var segunda = new DateOnly(2026, 11, 23);

        var nomes = Enumerable.Range(0, 7).Select(i => FormatadorEmPortugues.DiaDaSemana(segunda.AddDays(i)));

        Assert.Equal(["Seg", "Ter", "Qua", "Qui", "Sex", "Sáb", "Dom"], nomes);
    }

    [Fact]
    public void Os_meses_saem_abreviados_em_portugues()
    {
        var nomes = Enumerable.Range(1, 12).Select(FormatadorEmPortugues.Mes);

        Assert.Equal(
            ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"], nomes);
    }

    [Theory]
    [InlineData(2026, 11, 28, "Sáb 28/11")]
    [InlineData(2026, 12, 6, "Dom 6/12")]
    [InlineData(2027, 1, 4, "Seg 4/01")]
    public void O_dia_sai_como_dia_da_semana_dia_barra_mes(int ano, int mes, int dia, string esperado)
    {
        Assert.Equal(esperado, FormatadorEmPortugues.Dia(new DateOnly(ano, mes, dia)));
        Assert.Equal(esperado, FormatadorEmPortugues.Dia(Sp(ano, mes, dia, 15)));
    }

    [Fact]
    public void O_intervalo_sai_com_hora_e_minuto_e_travessao()
    {
        Assert.Equal("09:00–13:00", FormatadorEmPortugues.Intervalo(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));
        Assert.Equal("08:05–08:35", FormatadorEmPortugues.Intervalo(Sp(2026, 11, 28, 8, 5), Sp(2026, 11, 28, 8, 35)));
    }

    [Fact]
    public void O_pedaco_que_vai_ate_a_meia_noite_do_dia_seguinte_acaba_em_24h()
    {
        Assert.Equal("23:00–24:00", FormatadorEmPortugues.Intervalo(Sp(2026, 11, 29, 23), Sp(2026, 11, 30, 0)));
        Assert.Equal("00:00–02:00", FormatadorEmPortugues.Intervalo(Sp(2026, 11, 28, 0), Sp(2026, 11, 28, 2)));
    }

    [Theory]
    [InlineData(2026, 11, 23, "23 – 29 nov 2026")]
    [InlineData(2026, 11, 30, "30 nov – 6 dez 2026")]
    [InlineData(2026, 12, 28, "28 dez 2026 – 3 jan 2027")]
    public void A_semana_sai_pela_segunda_e_pelo_domingo(int ano, int mes, int dia, string esperado)
    {
        Assert.Equal(esperado, FormatadorEmPortugues.Semana(new DateOnly(ano, mes, dia)));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ja-JP")]
    [InlineData("ar-SA")]
    public void O_texto_nao_muda_com_a_cultura_da_thread(string cultura)
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(cultura);

            Assert.Equal("Sáb 28/11", FormatadorEmPortugues.Dia(new DateOnly(2026, 11, 28)));
            Assert.Equal("09:00–13:00", FormatadorEmPortugues.Intervalo(Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13)));
            Assert.Equal("23 – 29 nov 2026", FormatadorEmPortugues.Semana(new DateOnly(2026, 11, 23)));
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }
}
