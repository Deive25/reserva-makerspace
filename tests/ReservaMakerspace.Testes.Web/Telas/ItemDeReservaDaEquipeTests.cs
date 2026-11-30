using Bunit;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Componentes;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>O modo da Equipe do <c>ItemDeReserva</c> (plano do 1.9, decisão 4) e o modo de sempre, que não muda.</summary>
public class ItemDeReservaDaEquipeTests : BunitContext
{
    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    private static ReservaResposta Reserva(SituacaoDaReserva situacao, int dia = 28, string? motivo = null, string? canceladaPor = null) =>
        new(
            Guid.NewGuid(), Guid.NewGuid(), "Impressora FDM 1", "Impressora FDM", Guid.NewGuid(), "Ana Aluna",
            new DateTimeOffset(2026, 11, dia, 9, 0, 0, SaoPaulo), new DateTimeOffset(2026, 11, dia, 13, 0, 0, SaoPaulo),
            FinalidadeDaReserva.ProjetoPessoal, null, null, situacao, ContextoDoWeb.AgoraInicial.AddDays(-3),
            situacao == SituacaoDaReserva.Ativa ? null : ContextoDoWeb.AgoraInicial.AddDays(-1), canceladaPor, motivo);

    private IRenderedComponent<ItemDeReserva> Item(ReservaResposta reserva, bool equipe) =>
        Render<ItemDeReserva>(p => p
            .Add(i => i.Reserva, reserva)
            .Add(i => i.Agora, ContextoDoWeb.AgoraInicial)
            .Add(i => i.ModoDaEquipe, equipe));

    [Fact]
    public void No_modo_da_equipe_mostra_o_operador_e_nao_oferece_cancelar_nem_na_ativa_futura()
    {
        var item = Item(Reserva(SituacaoDaReserva.Ativa), equipe: true);

        Assert.Contains("Operador: Ana Aluna", item.Find("li").TextContent);
        Assert.Empty(item.FindAll("button"));
    }

    [Fact]
    public void No_modo_de_sempre_nao_mostra_o_operador_e_oferece_cancelar()
    {
        var item = Item(Reserva(SituacaoDaReserva.Ativa), equipe: false);

        Assert.DoesNotContain("Operador", item.Find("li").TextContent);
        Assert.Equal("Cancelar", Assert.Single(item.FindAll("button")).TextContent);
    }

    [Theory]
    [InlineData(true, "Cancelada pelo dono")]
    [InlineData(false, "Cancelada por você")]
    public void A_reserva_cancelada_pelo_dono_muda_o_texto_conforme_o_modo(bool equipe, string esperado)
    {
        var item = Item(Reserva(SituacaoDaReserva.CanceladaPeloDono, canceladaPor: "Ana Aluna"), equipe);

        Assert.Contains(esperado, item.Find(".chip").TextContent);
        Assert.Equal("neutra", item.Find(".chip").ClassList.Last());
        Assert.DoesNotContain("Ana Aluna", item.Find(".motivo, .quando").TextContent);
    }
}
