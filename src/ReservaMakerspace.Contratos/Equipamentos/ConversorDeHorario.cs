using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ReservaMakerspace.Contratos.Equipamentos;

/// <summary>
/// O horário da janela de disponibilidade no JSON: sempre <c>"HH:mm"</c> ("08:00"), no pedido e na resposta (plano do 1.12,
/// decisão 8). O conversor padrão do System.Text.Json escreveria <c>"08:00:00"</c> e a tela precisaria cortar os segundos;
/// e um horário com segundos ("08:00:30") não faz sentido numa janela de minutos cheios, então é recusado (400).
/// Vai por atributo nas propriedades (e não nas opções da API) para a API e a tela lerem e escreverem do mesmo jeito.
/// </summary>
public sealed class ConversorDeHorario : JsonConverter<TimeOnly>
{
    public const string Formato = "HH:mm";

    public const string Mensagem = "Use o horário no formato HH:mm, por exemplo 08:00.";

    public override TimeOnly Read(ref Utf8JsonReader reader, Type tipo, JsonSerializerOptions opcoes)
    {
        if (reader.TokenType == JsonTokenType.String
            && TimeOnly.TryParseExact(reader.GetString(), Formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out var horario))
        {
            return horario;
        }

        throw new JsonException(Mensagem);
    }

    public override void Write(Utf8JsonWriter escritor, TimeOnly valor, JsonSerializerOptions opcoes) =>
        escritor.WriteStringValue(valor.ToString(Formato, CultureInfo.InvariantCulture));
}
