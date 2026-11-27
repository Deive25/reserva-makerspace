namespace ReservaMakerspace.Web.Tempo;

/// <summary>A semana pedida à API: <c>[De, Ate)</c> em UTC, de segunda 00:00 em São Paulo à segunda seguinte.</summary>
public readonly record struct JanelaDaSemana(DateTimeOffset De, DateTimeOffset Ate);

/// <summary>
/// Um trecho de um intervalo dentro de um único dia de São Paulo. <see cref="Fim"/> pode ser a meia-noite do dia seguinte
/// (24:00). <see cref="ContinuaDoAntes"/> e <see cref="ContinuaDepois"/> dizem que o intervalo inteiro vai além do trecho
/// (virou o dia ou saiu da semana), e a tela corta o bloco nessa borda.
/// </summary>
public readonly record struct PedacoDoDia(
    DateOnly Dia,
    DateTimeOffset Inicio,
    DateTimeOffset Fim,
    bool ContinuaDoAntes,
    bool ContinuaDepois);

/// <summary>
/// Todo o fuso da tela passa por aqui (plano do 1.8, decisão 6): a API fala em UTC e a tela mostra e lê em
/// <c>America/Sao_Paulo</c>, qualquer que seja o fuso do navegador (spec §4.1). O "agora" vem do <see cref="TimeProvider"/>.
/// </summary>
public sealed class Horarios(TimeProvider relogio)
{
    /// <summary>O fuso fixo do parque. O Blazor WebAssembly carrega os dados de fuso junto, então o id IANA funciona no navegador.</summary>
    public static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public DateTimeOffset Agora => ParaSaoPaulo(relogio.GetUtcNow());

    public DateOnly Hoje => DiaDe(Agora);

    /// <summary>O mesmo instante, com o deslocamento de São Paulo.</summary>
    public static DateTimeOffset ParaSaoPaulo(DateTimeOffset instante) => TimeZoneInfo.ConvertTime(instante, Fuso);

    /// <summary>Lê um horário digitado (sem fuso, como o <c>datetime-local</c>) como horário de São Paulo.</summary>
    public static DateTimeOffset DeSaoPaulo(DateTime horaDigitada)
    {
        var semFuso = DateTime.SpecifyKind(horaDigitada, DateTimeKind.Unspecified);
        return new DateTimeOffset(semFuso, Fuso.GetUtcOffset(semFuso));
    }

    /// <summary>O dia do calendário de São Paulo em que o instante cai.</summary>
    public static DateOnly DiaDe(DateTimeOffset instante) => DateOnly.FromDateTime(ParaSaoPaulo(instante).DateTime);

    /// <summary>A segunda-feira da semana (segunda a domingo) do dia.</summary>
    public static DateOnly SegundaDa(DateOnly dia) => dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));

    /// <summary>A meia-noite de São Paulo que abre o dia.</summary>
    public static DateTimeOffset InicioDoDia(DateOnly dia) => DeSaoPaulo(dia.ToDateTime(TimeOnly.MinValue));

    /// <summary>Segunda 00:00 em São Paulo da semana que contém o instante.</summary>
    public static DateTimeOffset InicioDaSemana(DateTimeOffset instante) => InicioDoDia(SegundaDa(DiaDe(instante)));

    public DateTimeOffset InicioDaSemanaAtual() => InicioDaSemana(relogio.GetUtcNow());

    /// <summary>O <c>de</c> e o <c>ate</c> (em UTC) da semana que começa na segunda dada.</summary>
    public static JanelaDaSemana Janela(DateOnly segunda) =>
        new(InicioDoDia(segunda).ToUniversalTime(), InicioDoDia(segunda.AddDays(7)).ToUniversalTime());

    /// <summary>
    /// Corta <c>[inicio, fim)</c> em trechos por dia de São Paulo, só dentro da semana que começa na segunda dada.
    /// O trecho que começa antes da semana ou acaba depois sai cortado na borda.
    /// </summary>
    public static IReadOnlyList<PedacoDoDia> CortarPorDia(DateTimeOffset inicio, DateTimeOffset fim, DateOnly segunda)
    {
        var pedacos = new List<PedacoDoDia>();
        for (var i = 0; i < 7; i++)
        {
            var dia = segunda.AddDays(i);
            var abre = InicioDoDia(dia);
            var fecha = InicioDoDia(dia.AddDays(1));
            var de = inicio > abre ? inicio : abre;
            var ate = fim < fecha ? fim : fecha;
            if (de < ate)
            {
                pedacos.Add(new PedacoDoDia(
                    dia, ParaSaoPaulo(de), ParaSaoPaulo(ate), ContinuaDoAntes: inicio < de, ContinuaDepois: fim > ate));
            }
        }

        return pedacos;
    }
}
