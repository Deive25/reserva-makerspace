using ReservaMakerspace.Web.Tempo;

namespace ReservaMakerspace.Testes.Web.Tempo;

/// <summary>Os dias e o horário da janela de uma máquina em português (plano do 1.12, decisão 10): "seg–sex, 8h–18h".</summary>
public class JanelaEmPortuguesTests
{
    private const DayOfWeek Seg = DayOfWeek.Monday;
    private const DayOfWeek Ter = DayOfWeek.Tuesday;
    private const DayOfWeek Qua = DayOfWeek.Wednesday;
    private const DayOfWeek Qui = DayOfWeek.Thursday;
    private const DayOfWeek Sex = DayOfWeek.Friday;
    private const DayOfWeek Sab = DayOfWeek.Saturday;
    private const DayOfWeek Dom = DayOfWeek.Sunday;

    public static TheoryData<DayOfWeek[], string> Dias => new()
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
        { [Sex, Sab, Dom], "sex–dom" }, // o domingo fecha a semana brasileira, e não abre
        { [Dom, Seg, Ter], "seg, ter e dom" }, // seg–ter e o domingo da outra ponta não são dias seguidos
        { [Seg, Ter, Qua, Qui, Sex, Sab], "seg–sáb" },
        { [Seg, Ter, Qua, Qui, Sex, Sab, Dom], "todos os dias" },
    };

    [Theory]
    [MemberData(nameof(Dias))]
    public void Os_dias_saem_na_ordem_da_semana_e_como_intervalo_so_com_tres_ou_mais_seguidos(DayOfWeek[] dias, string esperado) =>
        Assert.Equal(esperado, FormatadorEmPortugues.Dias(dias));

    [Theory]
    [InlineData(8, 0, "8h")]
    [InlineData(18, 0, "18h")]
    [InlineData(17, 30, "17h30")]
    [InlineData(9, 5, "9h05")]
    [InlineData(0, 0, "0h")]
    public void O_horario_sai_sem_zero_a_esquerda_e_com_os_minutos_so_quando_ha(int hora, int minuto, string esperado) =>
        Assert.Equal(esperado, FormatadorEmPortugues.Hora(new TimeOnly(hora, minuto)));

    [Fact]
    public void A_janela_junta_os_dias_e_o_horario()
    {
        Assert.Equal("seg–sex, 8h–18h", FormatadorEmPortugues.Janela([Seg, Ter, Qua, Qui, Sex], new TimeOnly(8, 0), new TimeOnly(18, 0)));
        Assert.Equal("seg, qua e sex, 8h–17h", FormatadorEmPortugues.Janela([Sex, Seg, Qua], new TimeOnly(8, 0), new TimeOnly(17, 0)));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("ar-SA")]
    public void O_texto_da_janela_nao_muda_com_a_cultura_da_thread(string cultura)
    {
        var anterior = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(cultura);

            Assert.Equal("seg–sex, 8h–17h30", FormatadorEmPortugues.Janela([Seg, Ter, Qua, Qui, Sex], new TimeOnly(8, 0), new TimeOnly(17, 30)));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = anterior;
        }
    }
}
