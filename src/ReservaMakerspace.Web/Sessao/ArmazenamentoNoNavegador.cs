using Microsoft.JSInterop;

namespace ReservaMakerspace.Web.Sessao;

/// <summary>
/// O <c>sessionStorage</c> do navegador, chamado direto pelo <see cref="IJSRuntime"/> (sem arquivo .js próprio).
/// Acaba com a aba: num computador compartilhado, quem fecha a aba sai (plano do 1.8, decisão 5).
/// </summary>
public sealed class ArmazenamentoNoNavegador(IJSRuntime js) : IArmazenamentoDaSessao
{
    public ValueTask<string?> LerAsync(string chave) => js.InvokeAsync<string?>("sessionStorage.getItem", chave);

    public ValueTask GravarAsync(string chave, string valor) => js.InvokeVoidAsync("sessionStorage.setItem", chave, valor);

    public ValueTask RemoverAsync(string chave) => js.InvokeVoidAsync("sessionStorage.removeItem", chave);
}
