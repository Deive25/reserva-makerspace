using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ReservaMakerspace.Api.Demonstracao;

/// <summary>
/// Responde 404 quando o modo demonstração está desligado, para a rota não revelar que existe. É um filtro de
/// recurso, que roda antes da validação do corpo: sem o modo, até um corpo inválido dá 404, e não 400.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SomenteNoModoDemonstracaoAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext contexto)
    {
        var modo = contexto.HttpContext.RequestServices.GetRequiredService<ModoDemonstracao>();
        if (!modo.Ativo)
        {
            contexto.Result = new NotFoundResult();
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext contexto)
    {
    }
}
