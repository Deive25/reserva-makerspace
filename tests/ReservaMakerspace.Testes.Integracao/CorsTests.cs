using System.Net;

namespace ReservaMakerspace.Testes.Integracao;

/// <summary>
/// O CORS que deixa o Blazor (outra origem) chamar a API (plano do 1.8, decisão 3; item 9 do Foco). O <i>preflight</i>
/// é um <c>OPTIONS</c> sem token numa rota protegida: só passa se o CORS vier antes da autenticação. Nenhum teste toca
/// o banco, então a fábrica não sobe container.
/// </summary>
public class CorsTests
{
    private const string OrigemPermitida = "https://web.makerspace.example";
    private const string OutraOrigem = "https://outro.example";
    private const string ConnectionStringQualquer = "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x";

    private static FabricaSemBanco NovaFabrica(params string[] origens)
    {
        var configuracao = ConfiguracaoDeTeste.Para(ConnectionStringQualquer, ConfiguracaoDeTeste.NovaChave(), aplicarMigracoes: false);
        if (origens.Length == 0)
        {
            // O WebApplicationFactory roda em Development e leria a origem do appsettings.Development.json:
            // uma entrada vazia a substitui e vale como "nenhuma origem".
            configuracao["Cors:Origens:0"] = "";
        }

        for (var i = 0; i < origens.Length; i++)
        {
            configuracao[$"Cors:Origens:{i}"] = origens[i];
        }

        return new FabricaSemBanco(configuracao);
    }

    private static HttpRequestMessage Preflight(string rota, string origem)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Options, rota);
        pedido.Headers.Add("Origin", origem);
        pedido.Headers.Add("Access-Control-Request-Method", "POST");
        pedido.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return pedido;
    }

    private static string? Cabecalho(HttpResponseMessage resposta, string nome) =>
        resposta.Headers.TryGetValues(nome, out var valores) ? string.Join(",", valores) : null;

    [Fact]
    public async Task Preflight_da_origem_configurada_numa_rota_protegida_libera_a_origem_e_os_cabecalhos()
    {
        using var fabrica = NovaFabrica(OrigemPermitida);
        using var cliente = fabrica.CreateClient();

        var resposta = await cliente.SendAsync(Preflight("/reservas", OrigemPermitida), TestContext.Current.CancellationToken);

        Assert.True(resposta.IsSuccessStatusCode, $"O preflight não pode cair no 401: {resposta.StatusCode}");
        Assert.Equal(OrigemPermitida, Cabecalho(resposta, "Access-Control-Allow-Origin"));
        Assert.Contains("POST", Cabecalho(resposta, "Access-Control-Allow-Methods"));
        var cabecalhos = Cabecalho(resposta, "Access-Control-Allow-Headers")!;
        Assert.Contains("authorization", cabecalhos, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("content-type", cabecalhos, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Preflight_de_outra_origem_nao_recebe_o_cabecalho_de_CORS()
    {
        using var fabrica = NovaFabrica(OrigemPermitida);
        using var cliente = fabrica.CreateClient();

        var resposta = await cliente.SendAsync(Preflight("/reservas", OutraOrigem), TestContext.Current.CancellationToken);

        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Sem_origens_configuradas_o_CORS_nao_liga()
    {
        using var fabrica = NovaFabrica();
        using var cliente = fabrica.CreateClient();

        var resposta = await cliente.SendAsync(Preflight("/reservas", OrigemPermitida), TestContext.Current.CancellationToken);

        Assert.Null(Cabecalho(resposta, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task O_401_da_origem_configurada_tambem_leva_o_cabecalho_para_o_navegador_ler_o_status()
    {
        using var fabrica = NovaFabrica(OrigemPermitida);
        using var cliente = fabrica.CreateClient();
        using var pedido = new HttpRequestMessage(HttpMethod.Get, "/me");
        pedido.Headers.Add("Origin", OrigemPermitida);

        var resposta = await cliente.SendAsync(pedido, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Equal(OrigemPermitida, Cabecalho(resposta, "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task A_origem_de_desenvolvimento_vem_do_appsettings_da_API_para_o_Blazor_local()
    {
        // Sem configurar nada: vale o appsettings.Development.json (o Blazor roda em http://localhost:5180).
        using var fabrica = new FabricaSemBanco(ConfiguracaoDeTeste.Para(
            ConnectionStringQualquer, ConfiguracaoDeTeste.NovaChave(), aplicarMigracoes: false));
        using var cliente = fabrica.CreateClient();

        var resposta = await cliente.SendAsync(Preflight("/reservas", "http://localhost:5180"), TestContext.Current.CancellationToken);

        Assert.Equal("http://localhost:5180", Cabecalho(resposta, "Access-Control-Allow-Origin"));
    }
}
