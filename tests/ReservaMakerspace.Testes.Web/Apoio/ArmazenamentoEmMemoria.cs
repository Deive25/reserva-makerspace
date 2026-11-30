using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Apoio;

/// <summary>O <c>sessionStorage</c> dos testes: um dicionário, sem navegador.</summary>
public sealed class ArmazenamentoEmMemoria : IArmazenamentoDaSessao
{
    private readonly Dictionary<string, string> _valores = [];

    public IReadOnlyDictionary<string, string> Valores => _valores;

    public void Definir(string chave, string valor) => _valores[chave] = valor;

    public ValueTask<string?> LerAsync(string chave) =>
        ValueTask.FromResult(_valores.TryGetValue(chave, out var valor) ? valor : null);

    public ValueTask GravarAsync(string chave, string valor)
    {
        _valores[chave] = valor;
        return ValueTask.CompletedTask;
    }

    public ValueTask RemoverAsync(string chave)
    {
        _valores.Remove(chave);
        return ValueTask.CompletedTask;
    }
}
