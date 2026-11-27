using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ReservaMakerspace.Web.Tempo;

namespace ReservaMakerspace.Web;

public static class ServicosDoWeb
{
    /// <summary>Os serviços do Web que não dependem do navegador: o relógio e o fuso de São Paulo.</summary>
    public static IServiceCollection AdicionarServicosDoWeb(this IServiceCollection servicos)
    {
        servicos.TryAddSingleton(TimeProvider.System);
        servicos.AddScoped<Horarios>();
        return servicos;
    }
}
