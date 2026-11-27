using System.Text.Json;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Web.Comunicacao;

namespace ReservaMakerspace.Web.Sessao;

/// <summary>
/// A sessão de quem entrou: a <see cref="RespostaDeLogin"/> inteira (token, <c>expiraEm</c> e o usuário com o papel),
/// guardada no armazenamento da aba. Acaba em três casos: "Sair", <c>expiraEm</c> vencido ao ler (pelo
/// <see cref="TimeProvider"/>) e um 401 da API (plano do 1.8, decisão 5).
/// </summary>
public sealed class ServicoDeSessao(IArmazenamentoDaSessao armazenamento, TimeProvider relogio)
{
    public const string Chave = "reserva-makerspace:sessao";

    private RespostaDeLogin? _atual;
    private bool _carregada;

    /// <summary>Avisa que alguém entrou ou saiu (o provedor de autenticação reage).</summary>
    public event Action? Mudou;

    /// <summary>A sessão válida, ou <c>null</c> (sem sessão, ilegível ou vencida: nos dois últimos casos ela é descartada).</summary>
    public async ValueTask<RespostaDeLogin?> ObterAsync()
    {
        if (!_carregada)
        {
            _atual = await LerDoArmazenamentoAsync();
            _carregada = true;
        }

        if (_atual is not null && _atual.ExpiraEm <= relogio.GetUtcNow())
        {
            _atual = null;
            await armazenamento.RemoverAsync(Chave);
        }

        return _atual;
    }

    public async Task EntrarAsync(RespostaDeLogin resposta)
    {
        _atual = resposta;
        _carregada = true;
        await armazenamento.GravarAsync(Chave, JsonSerializer.Serialize(resposta, OpcoesDeJson.Padrao));
        Mudou?.Invoke();
    }

    /// <summary>"Sair" e o 401 da API: limpa a sessão e avisa.</summary>
    public async Task SairAsync()
    {
        _atual = null;
        _carregada = true;
        await armazenamento.RemoverAsync(Chave);
        Mudou?.Invoke();
    }

    private async ValueTask<RespostaDeLogin?> LerDoArmazenamentoAsync()
    {
        var texto = await armazenamento.LerAsync(Chave);
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<RespostaDeLogin>(texto, OpcoesDeJson.Padrao);
        }
        catch (JsonException)
        {
            // Um valor que não é uma sessão (outra versão do app, lixo): descarta em vez de quebrar a tela.
            await armazenamento.RemoverAsync(Chave);
            return null;
        }
    }
}
