using System.Net;
using System.Text.Json;
using System.Web;
using Bunit;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Contratos.Manutencoes;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Apoio;

/// <summary>
/// O catálogo e a agenda de exemplo para os testes das telas de agenda e de reserva. A API falsa responde o catálogo
/// (<c>GET /tipos-de-equipamento</c> e <c>GET /equipamentos</c>), a agenda da máquina pedida e, no <c>POST /reservas</c>,
/// o que o teste puser em <see cref="RespostaDoPost"/>.
/// </summary>
public abstract class ContextoDaAgenda : ContextoDoWeb
{
    protected const string FocoDoBlazor = "Blazor._internal.domWrapper.focus";

    public static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    public static readonly Guid TipoFdm = Guid.Parse("11111111-0000-0000-0000-000000000001");
    public static readonly Guid TipoResina = Guid.Parse("11111111-0000-0000-0000-000000000002");
    public static readonly Guid Fdm1 = Guid.Parse("22222222-0000-0000-0000-000000000001");
    public static readonly Guid Fdm2 = Guid.Parse("22222222-0000-0000-0000-000000000002");
    public static readonly Guid Fdm3 = Guid.Parse("22222222-0000-0000-0000-000000000003");
    public static readonly Guid Resina = Guid.Parse("22222222-0000-0000-0000-000000000004");
    public static readonly Guid ScannerInativo = Guid.Parse("22222222-0000-0000-0000-000000000005");

    protected ContextoDaAgenda()
    {
        Api.Responder = Responder;
        // O FocusAsync do Blazor chama este método de JavaScript; o bUnit só o registra.
        JSInterop.SetupVoid(FocoDoBlazor, _ => true);
    }

    protected static readonly TipoDeEquipamentoResposta[] Tipos =
    [
        new(TipoFdm, "Impressora FDM", 720, true),
        new(TipoResina, "Impressora de resina", 480, true),
    ];

    protected static readonly EquipamentoResposta[] Maquinas =
    [
        new(Fdm1, "Impressora FDM 1", TipoFdm, "Impressora FDM", true, Dominio.Papel.Usuario, null),
        new(Fdm2, "Impressora FDM 2", TipoFdm, "Impressora FDM", true, Dominio.Papel.Usuario, null),
        new(Fdm3, "Impressora FDM 3", TipoFdm, "Impressora FDM", true, Dominio.Papel.Usuario, null),
        new(Resina, "Impressora de resina", TipoResina, "Impressora de resina", true, Dominio.Papel.Usuario, null),
        new(ScannerInativo, "Scanner 3D", TipoResina, "Impressora de resina", false, Dominio.Papel.Usuario, null),
    ];

    /// <summary>O catálogo que a API falsa devolve: começa igual a <see cref="Tipos"/>, e o teste pode acrescentar tipos.</summary>
    protected List<TipoDeEquipamentoResposta> CatalogoDeTipos { get; } = [.. Tipos];

    /// <summary>As máquinas que a API falsa devolve: começam iguais a <see cref="Maquinas"/>, e o teste pode acrescentar máquinas.</summary>
    protected List<EquipamentoResposta> CatalogoDeMaquinas { get; } = [.. Maquinas];

    /// <summary>As reservas e as manutenções que a agenda de <b>qualquer</b> máquina devolve.</summary>
    protected List<ReservaNaAgenda> ReservasDaAgenda { get; } = [];

    protected List<ManutencaoNaAgenda> ManutencoesDaAgenda { get; } = [];

    /// <summary>O que o <c>POST /reservas</c> responde; o padrão é um 201 com a reserva pedida.</summary>
    protected Func<PedidoRegistrado, HttpResponseMessage> RespostaDoPost { get; set; } = pedido => Criada(pedido);

    /// <summary>O <c>GET /me/reservas</c>.</summary>
    protected List<ReservaResposta> ReservasDaPessoa { get; } = [];

    /// <summary>O <c>POST /reservas/{id}/cancelamento</c>.</summary>
    protected Func<PedidoRegistrado, HttpResponseMessage> RespostaDoCancelamento { get; set; } =
        _ => ManipuladorFalso.Json(HttpStatusCode.OK, new { });

    protected static DateTimeOffset Sp(int ano, int mes, int dia, int hora = 0, int minuto = 0) =>
        new(ano, mes, dia, hora, minuto, 0, SaoPaulo);

    protected static ReservaNaAgenda Reserva(
        DateTimeOffset inicio, DateTimeOffset fim, FinalidadeDaReserva finalidade = FinalidadeDaReserva.ProjetoPessoal,
        bool minha = false, string? operador = null, string? solicitante = null) =>
        new(inicio, fim, finalidade, minha || operador is not null ? Guid.NewGuid() : null, operador, solicitante, minha);

    private Task<HttpResponseMessage> Responder(PedidoRegistrado pedido)
    {
        var caminho = pedido.Caminho;
        if (pedido.Metodo == HttpMethod.Get && caminho == "/tipos-de-equipamento")
        {
            return Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, CatalogoDeTipos));
        }

        if (pedido.Metodo == HttpMethod.Get && caminho == "/equipamentos")
        {
            return Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, CatalogoDeMaquinas));
        }

        if (pedido.Metodo == HttpMethod.Get && caminho.StartsWith("/equipamentos/", StringComparison.Ordinal) && caminho.EndsWith("/agenda", StringComparison.Ordinal))
        {
            var id = Guid.Parse(caminho.Split('/')[2]);
            var maquina = CatalogoDeMaquinas.First(m => m.Id == id);
            var consulta = HttpUtility.ParseQueryString(pedido.Consulta);
            var agenda = new AgendaResposta(
                id, maquina.Nome,
                DateTimeOffset.Parse(consulta["de"]!, System.Globalization.CultureInfo.InvariantCulture),
                DateTimeOffset.Parse(consulta["ate"]!, System.Globalization.CultureInfo.InvariantCulture),
                [.. ReservasDaAgenda], [.. ManutencoesDaAgenda]);
            return Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, agenda));
        }

        if (pedido.Metodo == HttpMethod.Post && caminho == "/reservas")
        {
            return Task.FromResult(RespostaDoPost(pedido));
        }

        if (pedido.Metodo == HttpMethod.Get && caminho == "/me/reservas")
        {
            return Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, ReservasDaPessoa));
        }

        if (pedido.Metodo == HttpMethod.Post && caminho.EndsWith("/cancelamento", StringComparison.Ordinal))
        {
            return Task.FromResult(RespostaDoCancelamento(pedido));
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    /// <summary>Um 201 que devolve a reserva descrita no corpo do pedido.</summary>
    protected static HttpResponseMessage Criada(PedidoRegistrado pedido)
    {
        using var corpo = JsonDocument.Parse(pedido.Corpo!);
        var raiz = corpo.RootElement;
        var equipamentoId = raiz.GetProperty("equipamentoId").GetGuid();
        var maquina = Maquinas.First(m => m.Id == equipamentoId);
        var reserva = new ReservaResposta(
            Guid.NewGuid(), equipamentoId, maquina.Nome, maquina.TipoNome, Guid.NewGuid(), "Ana Aluna",
            raiz.GetProperty("inicio").GetDateTimeOffset(), raiz.GetProperty("fim").GetDateTimeOffset(),
            Enum.Parse<FinalidadeDaReserva>(raiz.GetProperty("finalidade").GetString()!), null, null,
            SituacaoDaReserva.Ativa, ContextoDoWeb.AgoraInicial, null, null, null);
        return ManipuladorFalso.Json(HttpStatusCode.Created, reserva);
    }

    protected static HttpResponseMessage Problema(HttpStatusCode status, string detalhe, object? extensoes = null)
    {
        var dados = new Dictionary<string, object?> { ["status"] = (int)status, ["detail"] = detalhe };
        if (extensoes is not null)
        {
            foreach (var propriedade in extensoes.GetType().GetProperties())
            {
                dados[char.ToLowerInvariant(propriedade.Name[0]) + propriedade.Name[1..]] = propriedade.GetValue(extensoes);
            }
        }

        return ManipuladorFalso.Json(status, dados);
    }

    protected IRenderedComponent<Agenda> AbrirAgenda(string consulta = "")
    {
        Navegacao.NavigateTo("/agenda" + consulta);
        var tela = Render<Agenda>();
        tela.WaitForState(() => tela.FindAll(".dia-col").Count == 7 || tela.FindAll("[role=alert]").Count > 0);
        return tela;
    }

    protected PedidoRegistrado[] PedidosDeAgenda() =>
        [.. Api.Pedidos.Where(p => p.Metodo == HttpMethod.Get && p.Caminho.EndsWith("/agenda", StringComparison.Ordinal))];

    protected PedidoRegistrado[] PedidosDeReserva() =>
        [.. Api.Pedidos.Where(p => p.Metodo == HttpMethod.Post && p.Caminho == "/reservas")];

    protected static string Parametro(PedidoRegistrado pedido, string nome) =>
        HttpUtility.ParseQueryString(pedido.Consulta)[nome]!;
}
