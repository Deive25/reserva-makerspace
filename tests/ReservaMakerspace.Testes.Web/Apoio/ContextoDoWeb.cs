using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Web;
using ReservaMakerspace.Web.Comunicacao;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Apoio;

/// <summary>
/// O ambiente dos testes de componente: os serviços reais do Web, com o relógio falso (sexta, 27/11/2026, 17:40 em
/// São Paulo), o armazenamento em memória e a API falsa. Nada depende do navegador, do fuso ou da cultura da máquina.
/// </summary>
public abstract class ContextoDoWeb : BunitContext
{
    public static readonly DateTimeOffset AgoraInicial = new(2026, 11, 27, 20, 40, 0, TimeSpan.Zero);

    protected ContextoDoWeb()
    {
        Relogio = new FakeTimeProvider(AgoraInicial);
        Armazenamento = new ArmazenamentoEmMemoria();
        Api = new ManipuladorFalso();

        // O bUnit traz autorização de mentira; aqui vale a de verdade (provedor de autenticação e autorização do Web).
        Services.RemoveAll<IAuthorizationService>();
        Services.RemoveAll<IAuthorizationPolicyProvider>();
        Services.RemoveAll<AuthenticationStateProvider>();
        Services.AddSingleton<TimeProvider>(Relogio);
        Services.AddSingleton<IArmazenamentoDaSessao>(Armazenamento);
        Services.AdicionarServicosDoWeb();
        Services.AddScoped(sp => ClienteDaApi.Criar(sp, new Uri("http://api.teste/"), Api));
    }

    protected FakeTimeProvider Relogio { get; }

    protected ArmazenamentoEmMemoria Armazenamento { get; }

    protected ManipuladorFalso Api { get; }

    protected NavigationManager Navegacao => Services.GetRequiredService<NavigationManager>();

    /// <summary>O caminho atual, sem o endereço do servidor: "/login", "/agenda".</summary>
    protected string Caminho => new Uri(Navegacao.Uri).PathAndQuery;

    protected static RespostaDeLogin NovaResposta(
        Papel papel = Papel.Usuario, string nome = "Ana Aluna", DateTimeOffset? expiraEm = null) =>
        new(
            "token-de-teste",
            expiraEm ?? AgoraInicial.AddMinutes(60),
            new UsuarioResposta(Guid.Parse("00000000-0000-0000-0000-0000000000a1"), nome, "ana@teste.example", papel));

    /// <summary>Deixa uma sessão no armazenamento, como se a pessoa tivesse entrado antes de abrir a página.</summary>
    protected void ComSessao(RespostaDeLogin? resposta = null) =>
        Armazenamento.Definir(
            ServicoDeSessao.Chave, JsonSerializer.Serialize(resposta ?? NovaResposta(), OpcoesDeJson.Padrao));
}
