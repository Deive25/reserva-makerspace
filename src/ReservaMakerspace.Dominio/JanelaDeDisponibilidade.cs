namespace ReservaMakerspace.Dominio;

/// <summary>
/// Em que dias da semana e em que horário uma máquina aceita reserva (plano do 1.12, decisão 3). É a mesma janela
/// em todos os dias marcados, e a reserva precisa caber <b>inteira</b> nela: início e fim no mesmo dia, num dia marcado,
/// com <c>AbreAs ≤ início</c> e <c>fim ≤ FechaAs</c>. Como <c>AbreAs &lt; FechaAs</c>, a janela nunca atravessa a meia-noite.
/// Uma máquina sem janela (nula) aceita reserva 24 h, como antes. O dia e a hora são os do parque
/// (<see cref="FusoDoParque"/>), e não os de UTC em que a reserva chega.
/// </summary>
public sealed class JanelaDeDisponibilidade
{
    /// <summary>
    /// O fuso do parque, num lugar só do domínio (plano do 1.12, decisão 4). Uma reserva das 21h às 23h de segunda em
    /// São Paulo é 00h–02h de terça em UTC, e a regra precisa enxergar a segunda. O nome é o do banco IANA, que a imagem
    /// de runtime traz em <c>/usr/share/zoneinfo</c>.
    /// </summary>
    public static readonly TimeZoneInfo FusoDoParque = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    // O EF Core materializa a janela por este construtor, pelos nomes dos parâmetros (iguais aos das propriedades).
    public JanelaDeDisponibilidade(IReadOnlyList<DayOfWeek> dias, TimeOnly abreAs, TimeOnly fechaAs)
    {
        ArgumentNullException.ThrowIfNull(dias);
        if (dias.Count == 0)
        {
            throw new ArgumentException("Marque ao menos um dia da semana.", nameof(dias));
        }

        if (dias.Distinct().Count() != dias.Count)
        {
            throw new ArgumentException("Um dia da semana não pode se repetir.", nameof(dias));
        }

        if (abreAs >= fechaAs)
        {
            throw new ArgumentException("O horário de abrir precisa ser antes do de fechar.", nameof(abreAs));
        }

        // Em ordem fixa (a do DayOfWeek: domingo = 0), para a janela gravada não depender da ordem do pedido.
        Dias = dias.Order().ToArray();
        AbreAs = abreAs;
        FechaAs = fechaAs;
    }

    public IReadOnlyList<DayOfWeek> Dias { get; }

    public TimeOnly AbreAs { get; }

    public TimeOnly FechaAs { get; }

    /// <summary>A reserva <c>[inicio, fim)</c> cabe inteira na janela? Os dois extremos são aceitos (abrir e fechar exatos).</summary>
    public bool Comporta(DateTimeOffset inicio, DateTimeOffset fim)
    {
        var inicioNoParque = TimeZoneInfo.ConvertTime(inicio, FusoDoParque);
        var fimNoParque = TimeZoneInfo.ConvertTime(fim, FusoDoParque);

        return inicioNoParque.Date == fimNoParque.Date
            && Dias.Contains(inicioNoParque.DayOfWeek)
            && AbreAs <= TimeOnly.FromTimeSpan(inicioNoParque.TimeOfDay)
            && TimeOnly.FromTimeSpan(fimNoParque.TimeOfDay) <= FechaAs;
    }

    /// <summary>O texto das mensagens, por exemplo "seg, qua e sex, das 8h às 17h".</summary>
    public string Descrever()
    {
        // Segunda primeiro, como no calendário brasileiro (no DayOfWeek o domingo vale 0).
        var nomes = Dias.OrderBy(d => ((int)d + 6) % 7).Select(NomeCurto).ToArray();
        var dias = nomes.Length == 1
            ? nomes[0]
            : $"{string.Join(", ", nomes[..^1])} e {nomes[^1]}";
        return $"{dias}, das {Hora(AbreAs)} às {Hora(FechaAs)}";
    }

    private static string NomeCurto(DayOfWeek dia) => dia switch
    {
        DayOfWeek.Monday => "seg",
        DayOfWeek.Tuesday => "ter",
        DayOfWeek.Wednesday => "qua",
        DayOfWeek.Thursday => "qui",
        DayOfWeek.Friday => "sex",
        DayOfWeek.Saturday => "sáb",
        _ => "dom",
    };

    private static string Hora(TimeOnly hora) => hora.Minute == 0 ? $"{hora.Hour}h" : $"{hora.Hour}h{hora.Minute:00}";
}
