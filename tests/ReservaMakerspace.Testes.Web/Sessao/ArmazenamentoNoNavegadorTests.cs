using Bunit;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>A implementação real chama o <c>sessionStorage</c> do navegador (e não o <c>localStorage</c>) pelo interop.</summary>
public class ArmazenamentoNoNavegadorTests : BunitContext
{
    [Fact]
    public async Task Le_grava_e_remove_pelo_sessionStorage()
    {
        JSInterop.Setup<string?>("sessionStorage.getItem", "chave").SetResult("valor");
        JSInterop.SetupVoid("sessionStorage.setItem", "chave", "novo").SetVoidResult();
        JSInterop.SetupVoid("sessionStorage.removeItem", "chave").SetVoidResult();
        var armazenamento = new ArmazenamentoNoNavegador(JSInterop.JSRuntime);

        Assert.Equal("valor", await armazenamento.LerAsync("chave"));
        await armazenamento.GravarAsync("chave", "novo");
        await armazenamento.RemoverAsync("chave");

        JSInterop.VerifyInvoke("sessionStorage.getItem");
        JSInterop.VerifyInvoke("sessionStorage.setItem");
        JSInterop.VerifyInvoke("sessionStorage.removeItem");
    }
}
