using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ReservaMakerspace.Web;
using ReservaMakerspace.Web.Comunicacao;
using ReservaMakerspace.Web.Sessao;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// A única configuração do Web é a URL da API (wwwroot/appsettings.Development.json no desenvolvimento).
var urlDaApi = builder.Configuration["Api:Url"];
if (string.IsNullOrWhiteSpace(urlDaApi))
{
    throw new InvalidOperationException("Configure Api:Url (a URL da API) em wwwroot/appsettings.json.");
}

builder.Services.AdicionarServicosDoWeb();
builder.Services.AddScoped<IArmazenamentoDaSessao, ArmazenamentoNoNavegador>();
builder.Services.AddScoped(sp => ClienteDaApi.Criar(sp, new Uri(urlDaApi), new HttpClientHandler()));

await builder.Build().RunAsync();
