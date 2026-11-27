using System.Text.Json;
using System.Text.Json.Serialization;

namespace ReservaMakerspace.Web.Comunicacao;

/// <summary>
/// As regras de JSON da API, num lugar só (plano do 1.8, decisão 13): nomes em camelCase, enums como texto
/// ("Coordenacao") e horários com o fuso explícito (o <see cref="DateTimeOffset"/> sempre sai com o deslocamento).
/// O cliente e os testes usam estas mesmas opções.
/// </summary>
public static class OpcoesDeJson
{
    public static readonly JsonSerializerOptions Padrao = Criar();

    private static JsonSerializerOptions Criar()
    {
        var opcoes = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        opcoes.Converters.Add(new JsonStringEnumConverter());
        return opcoes;
    }
}
