using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using ReservaMakerspace.Api.Autenticacao;
using ReservaMakerspace.Api.Dados;
using ReservaMakerspace.Api.Demonstracao;
using ReservaMakerspace.Api.Erros;
using ReservaMakerspace.Api.Json;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// A connection string não tem valor padrão: sem ela a API nem sobe, e a mensagem diz o que configurar.
var connectionString = builder.Configuration.GetConnectionString("Makerspace");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Configure a connection string ConnectionStrings__Makerspace.");
}

// O mesmo vale para a chave do JWT (depois da connection string, para não mudar a mensagem anterior).
var jwt = OpcoesJwt.Ler(builder.Configuration);

builder.Services.AddDbContext<MakerspaceDbContext>(opcoes =>
    opcoes.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

builder.Services.AddAutenticacao(jwt);

// Modo demonstração (Demo:Ativa, falsa por padrão): redefine o banco na subida, cria as pessoas de exemplo sem senha,
// abre o POST /auth/demo e trava o papel das três contas. Só o Render liga (plano do 1.11, decisão 2).
var modoDemonstracao = ModoDemonstracao.Ler(builder.Configuration);
builder.Services.AddSingleton(modoDemonstracao);

builder.Services.AdicionarLimiteDeTentativas(builder.Configuration);

// CORS só liga quando há origens configuradas (Cors:Origens). Sem nenhuma, a API não responde a CORS, como antes.
// Libera qualquer cabeçalho (Authorization, Content-Type) e método, mas só para essas origens (plano do 1.8, decisão 3).
var origensPermitidas = (builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [])
    .Where(o => !string.IsNullOrWhiteSpace(o))
    .Select(o => o.Trim().TrimEnd('/'))
    .ToArray();
if (origensPermitidas.Length > 0)
{
    builder.Services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica =>
        politica.WithOrigins(origensPermitidas).AllowAnyHeader().AllowAnyMethod()));
}

builder.Services.AddHealthChecks().AddDbContextCheck<MakerspaceDbContext>();

builder.Services.AddProblemDetails(opcoes =>
    opcoes.CustomizeProblemDetails = contexto =>
    {
        var titulo = TitulosDeErro.Para(contexto.ProblemDetails.Status ?? contexto.HttpContext.Response.StatusCode);
        if (titulo is not null)
        {
            contexto.ProblemDetails.Title = titulo;
        }
    });

builder.Services
    // As chaves de `errors` seguem o nome do JSON (errors.senha), e não o da propriedade C# (Senha).
    .AddControllers(opcoes => opcoes.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()))
    // Número só como número ("120" em texto é recusado, ao contrário do padrão do ASP.NET); enums como texto.
    .AddJsonOptions(opcoes =>
    {
        opcoes.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        // Enums como texto ("Coordenacao"); número no lugar do nome é recusado.
        opcoes.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        // Horários só com o fuso explícito (Z ou -03:00): sem ele, o .NET leria no fuso do servidor.
        opcoes.JsonSerializerOptions.Converters.Add(new ConversorDeDataComFuso());
    });

builder.Services.AddOpenApi(opcoes => opcoes.AddDocumentTransformer((documento, _, _) =>
{
    // Declara o esquema Bearer (JWT): o Scalar mostra o campo do token e o envia nas chamadas.
    documento.Components ??= new OpenApiComponents();
    documento.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    documento.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
    };
    documento.Security ??= [];
    documento.Security.Add(new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", documento)] = [],
    });
    return Task.CompletedTask;
}));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// O CORS vem antes da autenticação: toda rota exige login (FallbackPolicy), e o preflight (OPTIONS) não leva token.
if (origensPermitidas.Length > 0)
{
    app.UseCors();
}

// O limite de tentativas vem depois do CORS: assim o 429 também leva os cabeçalhos de CORS e o navegador mostra o erro.
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Toda rota exige login (FallbackPolicy). Só as públicas são marcadas.
app.MapOpenApi().AllowAnonymous();
app.MapScalarApiReference().AllowAnonymous();
app.MapHealthChecks("/saude").AllowAnonymous();
// Só confirma que o processo respondeu, sem tocar no banco: o health check do Render e o aviso de "servidor acordando"
// do Web a usam sem acordar o Neon à toa.
app.MapHealthChecks("/saude/vivo", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapControllers();

// Uma instância só: aplicar as migrações aqui é suficiente (ADR 0002).
if (app.Configuration.GetValue("Banco:AplicarMigracoesNaSubida", true))
{
    await using var escopo = app.Services.CreateAsyncScope();
    var servicos = escopo.ServiceProvider;
    var banco = servicos.GetRequiredService<MakerspaceDbContext>();
    await banco.Database.MigrateAsync();

    // Modo demonstração: apaga os dados de todas as tabelas (menos o histórico das migrações) antes de recriar a
    // Coordenação inicial e os exemplos. Nunca roda sem Demo:Ativa.
    if (modoDemonstracao.Ativo)
    {
        await RedefinicaoDoBanco.AplicarAsync(banco, app.Logger);
    }

    await CoordenacaoInicial.AplicarAsync(
        banco,
        servicos.GetRequiredService<UserManager<Usuario>>(),
        app.Configuration,
        app.Logger);

    // Desligada por padrão: só o ambiente de desenvolvimento e o Compose ligam (ADR 0004). O modo demonstração
    // sempre aplica os exemplos, mas com as pessoas sem senha.
    if (modoDemonstracao.Ativo || app.Configuration.GetValue("DadosDeExemplo:Aplicar", false))
    {
        await DadosDeExemplo.AplicarAsync(
            banco,
            servicos.GetRequiredService<UserManager<Usuario>>(),
            app.Configuration,
            servicos.GetRequiredService<TimeProvider>(),
            app.Logger,
            semSenha: modoDemonstracao.Ativo);
    }
}

app.Run();

public partial class Program;
