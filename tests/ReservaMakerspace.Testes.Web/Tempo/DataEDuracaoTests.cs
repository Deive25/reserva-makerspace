using ReservaMakerspace.Web.Tempo;

namespace ReservaMakerspace.Testes.Web.Tempo;

/// <summary>Os formatos novos do 1.9 (decisão 10): a data com o ano e a duração em minutos.</summary>
public class DataEDuracaoTests
{
    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    [Theory]
    [InlineData(2027, 11, 29, "29/11/2027")]
    [InlineData(2026, 1, 4, "04/01/2026")]
    [InlineData(2026, 12, 31, "31/12/2026")]
    public void A_data_sai_como_dia_mes_ano_com_dois_digitos(int ano, int mes, int dia, string esperado)
    {
        Assert.Equal(esperado, FormatadorEmPortugues.Data(new DateOnly(ano, mes, dia)));
        Assert.Equal(esperado, FormatadorEmPortugues.Data(new DateTimeOffset(ano, mes, dia, 15, 30, 0, SaoPaulo)));
    }

    [Fact]
    public void A_data_segue_o_horario_recebido_sem_converter_o_fuso()
    {
        // 23:30 em São Paulo (-03:00) já é dia 30 em UTC: quem chama converte para São Paulo antes, e a data segue o horário dado.
        var noite = new DateTimeOffset(2026, 11, 29, 23, 30, 0, SaoPaulo);

        Assert.Equal("29/11/2026", FormatadorEmPortugues.Data(noite));
        Assert.Equal("30/11/2026", FormatadorEmPortugues.Data(noite.ToUniversalTime()));
    }

    [Theory]
    [InlineData(120, "2 h")]
    [InlineData(720, "12 h")]
    [InlineData(90, "1 h 30")]
    [InlineData(150, "2 h 30")]
    [InlineData(65, "1 h 05")]
    [InlineData(45, "45 min")]
    [InlineData(15, "15 min")]
    [InlineData(1, "1 min")]
    [InlineData(60, "1 h")]
    [InlineData(59, "59 min")]
    [InlineData(10080, "168 h")]
    public void A_duracao_sai_em_horas_e_minutos(int minutos, string esperado)
    {
        Assert.Equal(esperado, FormatadorEmPortugues.Duracao(minutos));
    }
}
