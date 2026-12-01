using Bunit;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// O cabeçalho de página e a ficha da reserva (plano do 1.10, decisão 7). O visual é conferido no navegador; aqui fica o que o
/// teste enxerga: o título com a linha que explica a tela e o texto do horário, que continua o mesmo na ficha.
/// </summary>
public class CabecalhoDasTelasTests : ContextoDaAgenda
{
    [Fact]
    public void A_agenda_tem_o_titulo_e_a_linha_que_explica_a_tela_no_cabecalho_de_pagina()
    {
        ComSessao();

        var tela = AbrirAgenda();

        var cabecalho = tela.Find(".cabecalho-pagina");
        Assert.Equal("Agenda", cabecalho.QuerySelector("h1")!.TextContent);
        Assert.Equal(
            "A semana de cada máquina. Clique numa hora livre para começar uma reserva.",
            cabecalho.QuerySelector(".subtitulo")!.TextContent);
    }

    [Fact]
    public void Minhas_reservas_usa_o_resumo_como_linha_do_cabecalho_e_a_ficha_mantem_o_texto_do_horario()
    {
        ReservasDaPessoa.Add(
            new ReservaResposta(
                Guid.NewGuid(), Fdm1, "Impressora FDM 1", "Impressora FDM", Guid.NewGuid(), "Ana Aluna",
                Sp(2026, 11, 28, 9), Sp(2026, 11, 28, 13), FinalidadeDaReserva.ProjetoPessoal, null, null,
                SituacaoDaReserva.Ativa, AgoraInicial.AddDays(-3), null, null, null));
        ComSessao();

        var tela = Render<MinhasReservas>();
        tela.WaitForElement(".item");

        Assert.Equal("1 ativa de 2 pessoais", tela.Find(".cabecalho-pagina .subtitulo.resumo").TextContent);
        var ficha = tela.Find(".item.cartao");
        // O horário é um bloco só, na div.quando, e o CSS é que o põe na coluna da esquerda.
        Assert.Equal("Sáb 28/11, 09:00–13:00", ficha.QuerySelector("div.quando")!.TextContent);
    }
}
