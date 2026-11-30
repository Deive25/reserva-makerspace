using Microsoft.Extensions.DependencyInjection;

namespace ReservaMakerspace.Web.Comunicacao;

public static class ClienteDaApi
{
    /// <summary>
    /// O <see cref="HttpClient"/> da API, com o manipulador da sessão na frente. No navegador, <paramref name="interno"/> é o
    /// <see cref="HttpClientHandler"/> (que usa o <c>fetch</c>); os testes passam um manipulador falso.
    /// </summary>
    public static HttpClient Criar(IServiceProvider servicos, Uri urlDaApi, HttpMessageHandler interno)
    {
        var manipulador = ActivatorUtilities.CreateInstance<ManipuladorDaSessao>(servicos);
        manipulador.InnerHandler = interno;
        return new HttpClient(manipulador) { BaseAddress = urlDaApi };
    }
}
