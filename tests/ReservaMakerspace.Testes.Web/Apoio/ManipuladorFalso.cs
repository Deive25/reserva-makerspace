using System.Net;
using System.Text;
using System.Text.Json;
using ReservaMakerspace.Web.Comunicacao;

namespace ReservaMakerspace.Testes.Web.Apoio;

/// <summary>O que o Web mandou para a API: o suficiente para o teste conferir rota, parâmetros, cabeçalho e corpo.</summary>
public sealed record PedidoRegistrado(
    HttpMethod Metodo,
    string Caminho,
    string Consulta,
    string? Autorizacao,
    string? Corpo);

/// <summary>
/// A API dos testes de componente. Responde JSON de verdade (serializado com as mesmas opções do cliente) e guarda
/// os pedidos. Por padrão responde 404; o teste troca <see cref="Responder"/>.
/// </summary>
public sealed class ManipuladorFalso : HttpMessageHandler
{
    private readonly List<PedidoRegistrado> _pedidos = [];

    public IReadOnlyList<PedidoRegistrado> Pedidos => _pedidos;

    public Func<PedidoRegistrado, Task<HttpResponseMessage>> Responder { get; set; } =
        _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

    public static HttpResponseMessage Json(HttpStatusCode status, object? corpo) => new(status)
    {
        Content = new StringContent(JsonSerializer.Serialize(corpo, OpcoesDeJson.Padrao), Encoding.UTF8, "application/json"),
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
    {
        var corpo = pedido.Content is null ? null : await pedido.Content.ReadAsStringAsync(cancelamento);
        var registrado = new PedidoRegistrado(
            pedido.Method,
            pedido.RequestUri!.AbsolutePath,
            pedido.RequestUri.Query,
            pedido.Headers.Authorization?.ToString(),
            corpo);
        _pedidos.Add(registrado);
        return await Responder(registrado);
    }
}
