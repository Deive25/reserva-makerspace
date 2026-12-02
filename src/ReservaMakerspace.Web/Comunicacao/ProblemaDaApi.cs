using System.Net;
using System.Text.Json;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Contratos.Manutencoes;
using ReservaMakerspace.Contratos.Reservas;

namespace ReservaMakerspace.Web.Comunicacao;

/// <summary>
/// O erro da API (ProblemDetails) lido num lugar só: o status, o <c>detail</c>, os <c>errors</c> por campo dos 400 e as
/// três listas dos 409 de agenda (<c>conflitos</c>, <c>maquinasLivres</c> e <c>manutencoes</c>). Uma lista é <c>null</c>
/// quando o campo nem veio no JSON (o 409 da restrição do banco não traz nenhuma), e vazia quando veio sem itens.
/// </summary>
public sealed record ProblemaDaApi(
    HttpStatusCode Status,
    string? Detalhe,
    IReadOnlyDictionary<string, string[]> Erros,
    List<ReservaNaAgenda>? Conflitos,
    List<EquipamentoResposta>? MaquinasLivres,
    List<ManutencaoNaAgenda>? Manutencoes)
{
    public const string SemConexao = "Não foi possível falar com o servidor.";

    /// <summary>O texto para mostrar: o <c>detail</c> da API, ou uma frase genérica quando a resposta não trouxe nenhum.</summary>
    public string Mensagem => string.IsNullOrWhiteSpace(Detalhe) ? "Não foi possível concluir o pedido." : Detalhe;

    /// <summary>
    /// O nome do campo de uma chave de <c>errors</c>. O 400 do formato de um campo vem como <c>janela.abreAs</c>; quando o JSON
    /// recusa o valor, vem com o caminho JSON (<c>$.janela.abreAs</c>, <c>$.janela.dias[0]</c>). As duas viram <c>janela.abreAs</c> e
    /// <c>janela.dias</c>, para o formulário achar o campo pelo mesmo nome.
    /// </summary>
    public static string NomeDoCampo(string chave)
    {
        var nome = chave.StartsWith("$.", StringComparison.Ordinal) ? chave[2..] : chave;
        return System.Text.RegularExpressions.Regex.Replace(nome, @"\[\d+\]", "");
    }

    /// <summary>As mensagens do 400 de um campo, nos dois formatos de chave (<see cref="NomeDoCampo"/>); vazio fora de um 400.</summary>
    public IEnumerable<string> ErrosDoCampo(string campo) =>
        Status == HttpStatusCode.BadRequest
            ? Erros.Where(e => string.Equals(NomeDoCampo(e.Key), campo, StringComparison.OrdinalIgnoreCase)).SelectMany(e => e.Value)
            : [];

    /// <summary>As mensagens do 400 de campos que o formulário não mostra: os que não estão em <paramref name="camposDoFormulario"/>.</summary>
    public IEnumerable<string> ErrosForaDe(IReadOnlyCollection<string> camposDoFormulario) =>
        Status == HttpStatusCode.BadRequest
            ? Erros.Where(e => !camposDoFormulario.Contains(NomeDoCampo(e.Key), StringComparer.OrdinalIgnoreCase)).SelectMany(e => e.Value)
            : [];

    public static async Task<ProblemaDaApi> LerAsync(HttpResponseMessage resposta, CancellationToken cancelamento = default)
    {
        string? detalhe = null;
        var erros = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        List<ReservaNaAgenda>? conflitos = null;
        List<EquipamentoResposta>? livres = null;
        List<ManutencaoNaAgenda>? manutencoes = null;

        try
        {
            var texto = await resposta.Content.ReadAsStringAsync(cancelamento);
            using var documento = JsonDocument.Parse(texto);
            var raiz = documento.RootElement;
            if (raiz.ValueKind == JsonValueKind.Object)
            {
                if (raiz.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String)
                {
                    detalhe = d.GetString();
                }

                if (raiz.TryGetProperty("errors", out var e) && e.ValueKind == JsonValueKind.Object)
                {
                    foreach (var campo in e.EnumerateObject().Where(c => c.Value.ValueKind == JsonValueKind.Array))
                    {
                        erros[campo.Name] = campo.Value.EnumerateArray()
                            .Where(m => m.ValueKind == JsonValueKind.String)
                            .Select(m => m.GetString()!)
                            .ToArray();
                    }
                }

                conflitos = Lista<ReservaNaAgenda>(raiz, "conflitos");
                livres = Lista<EquipamentoResposta>(raiz, "maquinasLivres");
                manutencoes = Lista<ManutencaoNaAgenda>(raiz, "manutencoes");
            }
        }
        catch (JsonException)
        {
            // Uma resposta que não é JSON (um proxy, um 502): fica só o status, e a tela usa a frase genérica.
        }

        return new ProblemaDaApi(resposta.StatusCode, detalhe, erros, conflitos, livres, manutencoes);
    }

    private static List<T>? Lista<T>(JsonElement raiz, string nome) =>
        raiz.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.Array
            ? valor.Deserialize<List<T>>(OpcoesDeJson.Padrao)
            : null;
}
