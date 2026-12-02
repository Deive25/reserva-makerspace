using System.Text.Json.Serialization;

namespace ReservaMakerspace.Contratos.Equipamentos;

/// <summary>A janela de disponibilidade de uma máquina, no mesmo formato do <see cref="PedidoDeJanela"/> (dias do .NET, horários "HH:mm").</summary>
public record JanelaResposta(
    IReadOnlyList<DayOfWeek> Dias,
    [property: JsonConverter(typeof(ConversorDeHorario))] TimeOnly AbreAs,
    [property: JsonConverter(typeof(ConversorDeHorario))] TimeOnly FechaAs);
