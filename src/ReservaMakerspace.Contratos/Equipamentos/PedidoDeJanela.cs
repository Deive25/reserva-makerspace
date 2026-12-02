using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace ReservaMakerspace.Contratos.Equipamentos;

/// <summary>
/// A janela de disponibilidade no corpo do POST e do PUT de máquina (plano do 1.12, decisão 8), por exemplo
/// <c>{ "dias": ["Monday", "Wednesday"], "abreAs": "08:00", "fechaAs": "17:00" }</c>. Os dias são o <see cref="DayOfWeek"/>
/// do .NET (em inglês, como o conversor de enums da API já escreve; a tela os mostra em português), e os horários, "HH:mm".
/// Os campos são opcionais no tipo para que um campo que falta vire um 400 com o nome dele, e não um erro genérico.
/// </summary>
public class PedidoDeJanela : IValidatableObject
{
    [Required(ErrorMessage = "Informe os dias da semana.")]
    [MinLength(1, ErrorMessage = "Marque ao menos um dia da semana.")]
    public List<DayOfWeek>? Dias { get; set; }

    [Required(ErrorMessage = "Informe o horário de abrir.")]
    [JsonConverter(typeof(ConversorDeHorario))]
    public TimeOnly? AbreAs { get; set; }

    [Required(ErrorMessage = "Informe o horário de fechar.")]
    [JsonConverter(typeof(ConversorDeHorario))]
    public TimeOnly? FechaAs { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (Dias is not null && Dias.Distinct().Count() != Dias.Count)
        {
            yield return new ValidationResult("Um dia da semana não pode se repetir.", [nameof(Dias)]);
        }

        if (AbreAs is { } abre && FechaAs is { } fecha && abre >= fecha)
        {
            yield return new ValidationResult(
                "O horário de abrir precisa ser antes do de fechar.", [nameof(FechaAs)]);
        }
    }
}
