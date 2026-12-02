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

    private static readonly string[] DiasPorExtenso = ["Domingo", "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado"];

    private static readonly string[] MesesPorExtenso =
        ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];

    public static string DiaDaSemana(DateOnly dia) => DiasDaSemana[(int)dia.DayOfWeek];

    public static string DiaDaSemana(DayOfWeek dia) => DiasDaSemana[(int)dia];

    /// <summary>A data do painel: "Terça, 1 de dezembro". Escrita à mão, sem a cultura do sistema.</summary>
    public static string DataPorExtenso(DateOnly dia) =>
        $"{DiasPorExtenso[(int)dia.DayOfWeek]}, {Numero(dia.Day)} de {MesesPorExtenso[dia.Month - 1]}";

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

    /// <summary>"29/11/2027": dia e mês com dois dígitos, e o ano. Recebe o horário já em São Paulo.</summary>
    public static string Data(DateOnly dia) => $"{Dois(dia.Day)}/{Dois(dia.Month)}/{Numero(dia.Year)}";

    public static string Data(DateTimeOffset instante) => Data(DateOnly.FromDateTime(instante.DateTime));

    /// <summary>Uma duração em minutos: "2 h", "12 h", "1 h 30", "45 min". Passa de 24 h sem virar dias: 10 080 sai "168 h".</summary>
    public static string Duracao(int minutos)
    {
        if (minutos < 60)
        {
            return $"{Numero(minutos)} min";
        }

        var horas = minutos / 60;
        var resto = minutos % 60;
        return resto == 0 ? $"{Numero(horas)} h" : $"{Numero(horas)} h {Dois(resto)}";
    }

    /// <summary>"8h" e "17h30": o horário de abrir ou fechar de uma janela, sem os zeros à esquerda.</summary>
    public static string Hora(TimeOnly horario) =>
        horario.Minute == 0 ? $"{Numero(horario.Hour)}h" : $"{Numero(horario.Hour)}h{Dois(horario.Minute)}";

    /// <summary>
    /// Os dias de uma janela, a semana começando na segunda (como no calendário brasileiro): "seg–sex" para três ou mais dias
    /// seguidos, "seg e ter" para dois, "seg, qua e sex" para os separados e "todos os dias" para os sete.
    /// </summary>
    public static string Dias(IEnumerable<DayOfWeek> dias)
    {
        var ordem = dias.Distinct().OrderBy(PosicaoNaSemana).ToArray();
        if (ordem.Length == 7)
        {
            return "todos os dias";
        }

        var nomes = ordem.Select(d => DiasDaSemana[(int)d].ToLowerInvariant()).ToArray();
        if (ordem.Length >= 3 && PosicaoNaSemana(ordem[^1]) - PosicaoNaSemana(ordem[0]) == ordem.Length - 1)
        {
            return $"{nomes[0]}–{nomes[^1]}";
        }

        return nomes.Length <= 1 ? string.Join("", nomes) : $"{string.Join(", ", nomes[..^1])} e {nomes[^1]}";
    }

    /// <summary>"seg–sex, 8h–18h" ou "seg, qua e sex, 8h–17h".</summary>
    public static string Janela(IEnumerable<DayOfWeek> dias, TimeOnly abreAs, TimeOnly fechaAs) =>
        $"{Dias(dias)}, {Hora(abreAs)}–{Hora(fechaAs)}";

    /// <summary>Segunda é 0 e domingo é 6; o <see cref="DayOfWeek"/> do .NET começa no domingo.</summary>
    private static int PosicaoNaSemana(DayOfWeek dia) => ((int)dia + 6) % 7;

    private static string Numero(int valor) => valor.ToString(CultureInfo.InvariantCulture);

    private static string Dois(int valor) => valor.ToString("00", CultureInfo.InvariantCulture);
}
