using System.Globalization;

namespace ReservaMakerspace.Web.Tempo;

/// <summary>
/// Os textos de dia, hora e semana em português, escritos à mão (plano do 1.8, decisão 6). Não usa a cultura do sistema:
/// o Blazor WebAssembly carrega só parte dos dados de cultura, conforme o idioma do navegador, e o texto não pode mudar
/// com ele. Recebe o horário já em São Paulo (<see cref="Horarios.ParaSaoPaulo"/>).
/// </summary>
public static class FormatadorEmPortugues
{
    private static readonly string[] DiasDaSemana = ["Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb"];

    private static readonly string[] Meses =
        ["jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out", "nov", "dez"];

    public static string DiaDaSemana(DateOnly dia) => DiasDaSemana[(int)dia.DayOfWeek];

    public static string Mes(int numero) => Meses[numero - 1];

    /// <summary>"Sáb 28/11".</summary>
    public static string Dia(DateOnly dia) => $"{DiaDaSemana(dia)} {Numero(dia.Day)}/{Dois(dia.Month)}";

    public static string Dia(DateTimeOffset instante) => Dia(DateOnly.FromDateTime(instante.DateTime));

    /// <summary>"09:00".</summary>
    public static string Hora(DateTimeOffset instante) => $"{Dois(instante.Hour)}:{Dois(instante.Minute)}";

    /// <summary>
    /// "09:00–13:00". Um fim na meia-noite de um dia depois do início sai como "24:00" (o trecho que vai até o fim do dia).
    /// </summary>
    public static string Intervalo(DateTimeOffset inicio, DateTimeOffset fim)
    {
        var fimTexto = fim.TimeOfDay == TimeSpan.Zero && fim.Date > inicio.Date ? "24:00" : Hora(fim);
        return $"{Hora(inicio)}–{fimTexto}";
    }

    /// <summary>
    /// O período de uma reserva, já em São Paulo: "Sáb 28/11, 09:00–13:00"; atravessando a meia-noite, "Sáb 28/11 22:00 – Dom 29/11 02:00".
    /// </summary>
    public static string Periodo(DateTimeOffset inicio, DateTimeOffset fim) =>
        inicio.Date == fim.Date
            ? $"{Dia(inicio)}, {Intervalo(inicio, fim)}"
            : $"{Dia(inicio)} {Hora(inicio)} – {Dia(fim)} {Hora(fim)}";

    /// <summary>"23 – 29 nov 2026"; cruzando meses, "30 nov – 6 dez 2026"; cruzando anos, "28 dez 2026 – 3 jan 2027".</summary>
    public static string Semana(DateOnly segunda)
    {
        var domingo = segunda.AddDays(6);
        if (segunda.Year != domingo.Year)
        {
            return $"{Numero(segunda.Day)} {Mes(segunda.Month)} {Numero(segunda.Year)} – {Numero(domingo.Day)} {Mes(domingo.Month)} {Numero(domingo.Year)}";
        }

        return segunda.Month == domingo.Month
            ? $"{Numero(segunda.Day)} – {Numero(domingo.Day)} {Mes(domingo.Month)} {Numero(domingo.Year)}"
            : $"{Numero(segunda.Day)} {Mes(segunda.Month)} – {Numero(domingo.Day)} {Mes(domingo.Month)} {Numero(domingo.Year)}";
    }

    private static string Numero(int valor) => valor.ToString(CultureInfo.InvariantCulture);

    private static string Dois(int valor) => valor.ToString("00", CultureInfo.InvariantCulture);
}
