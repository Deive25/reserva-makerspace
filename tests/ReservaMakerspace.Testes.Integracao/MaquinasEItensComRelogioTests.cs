using System.Net;
using Microsoft.Extensions.Time.Testing;
using ReservaMakerspace.Dominio;
using static ReservaMakerspace.Testes.Integracao.AuxiliarDeReservas;

namespace ReservaMakerspace.Testes.Integracao;

/// <summary>
/// O papel mínimo, a janela de disponibilidade e o tipo sem treinamento nas rotas de reserva, de disponibilidade e na
/// desmarcação (plano do 1.12, decisões 1, 2, 3, 5 e 6), com o relógio falso para as bordas ficarem exatas. O "agora" é uma
/// quarta-feira às 9h de São Paulo; a segunda-feira seguinte (15 de março) está a 5 dias, dentro dos 7 da reserva pessoal.
/// </summary>
public class MaquinasEItensComRelogioTests(BancosDeTeste bancos) : IClassFixture<BancosDeTeste>
{
    private static readonly DateTimeOffset T0 = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    private static DateTimeOffset NoParque(int dia, int hora, int minuto = 0) => new(2027, 3, dia, hora, minuto, 0, SaoPaulo);

    private async Task<FabricaComRelogio> NovaFabricaAsync() =>
        new(await bancos.NovoBancoAsync(), new FakeTimeProvider(T0));

    private static async Task<string> DetalheAsync(HttpResponseMessage resposta)
    {
        using var corpo = await Json.DocumentoAsync(resposta);
        return corpo.RootElement.GetProperty("detail").GetString()!;
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string detalhe)
    {
        Assert.Equal(status, resposta.StatusCode);
        Assert.Equal(detalhe, await DetalheAsync(resposta));
    }

    private static Task<HttpResponseMessage> DemandaAsync(HttpClient cliente, Guid maquinaId, DateTimeOffset inicio, DateTimeOffset fim) =>
        ReservarAsync(cliente, maquinaId, inicio, fim, "DemandaDoParque", solicitante: "Prof. Daniel");

    // ---- Papel mínimo ----

    [Fact]
    public async Task Maquina_da_Equipe_recusa_o_Usuario_com_403_e_aceita_a_Equipe_e_a_Coordenacao()
    {
        await using var fabrica = await NovaFabricaAsync();
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync();
        var maquina = await auxiliar.CriarMaquinaAsync(tipo.Id, papelMinimo: "Equipe");
        var usuario = await auxiliar.PessoaTreinadaAsync(tipo.Id);
        var equipe = await auxiliar.PessoaTreinadaAsync(tipo.Id, Papel.Equipe);
        var coordenacao = await auxiliar.PessoaTreinadaAsync(tipo.Id, Papel.Coordenacao);

        using (var cliente = await auxiliar.ClienteAsync(usuario))
        {
            await ConferirRecusaAsync(
                await ReservarAsync(cliente, maquina.Id, NoParque(15, 10), NoParque(15, 11)),
                HttpStatusCode.Forbidden, $"{maquina.Nome}: só a Equipe e a Coordenação reservam.");
            // A regra 7 vem primeiro: a mensagem da demanda, e não a do papel mínimo.
            await ConferirRecusaAsync(
                await DemandaAsync(cliente, maquina.Id, NoParque(15, 10), NoParque(15, 11)),
                HttpStatusCode.Forbidden, "Só a Equipe e a Coordenação criam uma demanda do parque.");
        }

        using (var cliente = await auxiliar.ClienteAsync(equipe))
        {
            Assert.Equal(
                HttpStatusCode.Created,
                (await ReservarAsync(cliente, maquina.Id, NoParque(15, 10), NoParque(15, 11))).StatusCode);
        }

        using (var cliente = await auxiliar.ClienteAsync(coordenacao))
        {
            Assert.Equal(
                HttpStatusCode.Created,
                (await ReservarAsync(cliente, maquina.Id, NoParque(15, 12), NoParque(15, 13))).StatusCode);
        }
    }

    [Fact]
    public async Task Maquina_so_da_Coordenacao_recusa_a_Equipe_nas_duas_finalidades_e_aceita_a_Coordenacao()
    {
        await using var fabrica = await NovaFabricaAsync();
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync();
        var maquina = await auxiliar.CriarMaquinaAsync(tipo.Id, papelMinimo: "Coordenacao");
        var equipe = await auxiliar.PessoaTreinadaAsync(tipo.Id, Papel.Equipe);
        var coordenacao = await auxiliar.PessoaTreinadaAsync(tipo.Id, Papel.Coordenacao);

        using (var cliente = await auxiliar.ClienteAsync(equipe))
        {
            var detalhe = $"{maquina.Nome}: só a Coordenação reserva.";
            await ConferirRecusaAsync(
                await ReservarAsync(cliente, maquina.Id, NoParque(15, 10), NoParque(15, 11)), HttpStatusCode.Forbidden, detalhe);
            await ConferirRecusaAsync(
                await DemandaAsync(cliente, maquina.Id, NoParque(15, 10), NoParque(15, 11)), HttpStatusCode.Forbidden, detalhe);
        }

        using (var cliente = await auxiliar.ClienteAsync(coordenacao))
        {
            Assert.Equal(
                HttpStatusCode.Created,
                (await DemandaAsync(cliente, maquina.Id, NoParque(15, 10), NoParque(15, 11))).StatusCode);
        }
    }

    // ---- Janela ----

    [Fact]
    public async Task Janela_aceita_exatamente_a_abertura_e_o_fechamento_e_recusa_um_minuto_fora_e_o_dia_nao_marcado()
    {
        await using var fabrica = await NovaFabricaAsync();
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync(minutosMaximos: 720);
        var maquina = await auxiliar.CriarMaquinaAsync(
            tipo.Id, prefixo: "Impressora de resina", janela: Janela(["Monday", "Wednesday", "Friday"], "08:00", "17:00"));
        var recusa = $"{maquina.Nome} só aceita reservas seg, qua e sex, das 8h às 17h.";
        var equipe = await auxiliar.PessoaTreinadaAsync(tipo.Id, Papel.Equipe);
        var usuario = await auxiliar.PessoaTreinadaAsync(tipo.Id);

        using var daEquipe = await auxiliar.ClienteAsync(equipe);
        // Começar exatamente na abertura e terminar exatamente no fechamento.
        Assert.Equal(HttpStatusCode.Created, (await DemandaAsync(daEquipe, maquina.Id, NoParque(15, 8), NoParque(15, 10))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await DemandaAsync(daEquipe, maquina.Id, NoParque(15, 15), NoParque(15, 17))).StatusCode);
        // Um minuto antes da abertura, um minuto depois do fechamento, e um dia que a janela não marca (terça).
        await ConferirRecusaAsync(
            await DemandaAsync(daEquipe, maquina.Id, NoParque(15, 7, 59), NoParque(15, 9)), HttpStatusCode.UnprocessableEntity, recusa);
        await ConferirRecusaAsync(
            await DemandaAsync(daEquipe, maquina.Id, NoParque(15, 16), NoParque(15, 17, 1)), HttpStatusCode.UnprocessableEntity, recusa);
        await ConferirRecusaAsync(
            await DemandaAsync(daEquipe, maquina.Id, NoParque(16, 9), NoParque(16, 10)), HttpStatusCode.UnprocessableEntity, recusa);
        // Atravessando a meia-noite.
        await ConferirRecusaAsync(
            await DemandaAsync(daEquipe, maquina.Id, NoParque(15, 22), NoParque(16, 1)), HttpStatusCode.UnprocessableEntity, recusa);

        // O projeto pessoal vale o mesmo: na quarta, dentro da janela, passa; na terça, não.
        using var doUsuario = await auxiliar.ClienteAsync(usuario);
        Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(doUsuario, maquina.Id, NoParque(17, 9), NoParque(17, 11))).StatusCode);
        await ConferirRecusaAsync(
            await ReservarAsync(doUsuario, maquina.Id, NoParque(16, 9), NoParque(16, 11)), HttpStatusCode.UnprocessableEntity, recusa);
    }

    [Fact]
    public async Task Maquina_sem_janela_aceita_uma_reserva_de_12_horas_que_comeca_as_18h()
    {
        await using var fabrica = await NovaFabricaAsync();
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync(minutosMaximos: 720);
        var maquina = await auxiliar.CriarMaquinaAsync(tipo.Id);
        var pessoa = await auxiliar.PessoaTreinadaAsync(tipo.Id);

        using var cliente = await auxiliar.ClienteAsync(pessoa);

        Assert.Equal(
            HttpStatusCode.Created,
            (await ReservarAsync(cliente, maquina.Id, NoParque(15, 18), NoParque(16, 6))).StatusCode);
    }

    [Fact]
    public async Task O_dia_da_janela_e_o_de_Sao_Paulo_e_nao_o_de_UTC()
    {
        await using var fabrica = await NovaFabricaAsync();
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync();
        var soSegunda = await auxiliar.CriarMaquinaAsync(tipo.Id, janela: Janela(["Monday"], "08:00", "23:00"));
        var soTerca = await auxiliar.CriarMaquinaAsync(tipo.Id, janela: Janela(["Tuesday"], "00:00", "23:00"));
        var pessoa = await auxiliar.PessoaTreinadaAsync(tipo.Id);
        // 21h–23h de segunda em São Paulo são 00h–02h de terça em UTC.
        var inicio = new DateTimeOffset(2027, 3, 16, 0, 0, 0, TimeSpan.Zero);
        var fim = inicio.AddHours(2);

        using var cliente = await auxiliar.ClienteAsync(pessoa);

        Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(cliente, soSegunda.Id, inicio, fim)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ReservarAsync(cliente, soTerca.Id, inicio, fim)).StatusCode);
    }

    // ---- O tipo que dispensa o treinamento ----

    [Fact]
    public async Task Num_tipo_que_nao_exige_treinamento_a_pessoa_sem_treinamento_reserva_e_no_que_exige_nao()
    {
        await using var fabrica = await NovaFabricaAsync();
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var item = await auxiliar.CriarTipoAsync(exigeTreinamento: false);
        var comum = await auxiliar.CriarTipoAsync(exigeTreinamento: true);
        var estacao = await auxiliar.CriarMaquinaAsync(item.Id);
        var impressora = await auxiliar.CriarMaquinaAsync(comum.Id);
        var semTreinamento = await fabrica.Contas.CriarAsync(Papel.Usuario);

        using var cliente = await auxiliar.ClienteAsync(semTreinamento);

        Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(cliente, estacao.Id, NoParque(15, 10), NoParque(15, 11))).StatusCode);
        await ConferirRecusaAsync(
            await ReservarAsync(cliente, impressora.Id, NoParque(15, 10), NoParque(15, 11)),
            HttpStatusCode.UnprocessableEntity,
            $"Sem treinamento válido em {comum.Nome} até o fim da reserva.");
    }

    // ---- As máquinas livres: a disponibilidade e o 409 ----

    private sealed record CenarioDeTipo(
        AuxiliarDeReservas Auxiliar,
        Guid TipoId,
        Guid Livre,
        Guid ForaDaJanela,
        Guid DaEquipe,
        Guid ComJanelaQueComporta);

    // Os prefixos põem as máquinas em ordem de nome: A, B, C e D.
    private static async Task<CenarioDeTipo> TipoComQuatroMaquinasAsync(FabricaComRelogio fabrica)
    {
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync();
        var a = await auxiliar.CriarMaquinaAsync(tipo.Id, prefixo: "A livre");
        var b = await auxiliar.CriarMaquinaAsync(tipo.Id, prefixo: "B só terça", janela: Janela(["Tuesday"], "08:00", "17:00"));
        var c = await auxiliar.CriarMaquinaAsync(tipo.Id, prefixo: "C da Equipe", papelMinimo: "Equipe");
        var d = await auxiliar.CriarMaquinaAsync(tipo.Id, prefixo: "D só segunda", janela: Janela(["Monday"], "08:00", "17:00"));
        return new CenarioDeTipo(auxiliar, tipo.Id, a.Id, b.Id, c.Id, d.Id);
    }

    private static async Task<List<Guid>> DisponibilidadeAsync(HttpClient cliente, Guid tipoId, DateTimeOffset inicio, DateTimeOffset fim)
    {
        var resposta = await cliente.GetAsync(
            $"/disponibilidade?tipoId={tipoId}&inicio={Horario(inicio)}&fim={Horario(fim)}", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var corpo = await Json.DocumentoAsync(resposta);
        return corpo.RootElement.EnumerateArray().Select(m => m.GetProperty("id").GetGuid()).ToList();
    }

    private static async Task<List<Guid>> MaquinasLivresDoConflitoAsync(HttpResponseMessage conflito)
    {
        Assert.Equal(HttpStatusCode.Conflict, conflito.StatusCode);
        using var corpo = await Json.DocumentoAsync(conflito);
        return corpo.RootElement.GetProperty("maquinasLivres").EnumerateArray().Select(m => m.GetProperty("id").GetGuid()).ToList();
    }

    [Fact]
    public async Task A_disponibilidade_deixa_de_fora_a_maquina_fora_da_janela_e_a_acima_do_papel_de_quem_pergunta()
    {
        await using var fabrica = await NovaFabricaAsync();
        var c = await TipoComQuatroMaquinasAsync(fabrica);
        var usuario = await fabrica.Contas.CriarAsync(Papel.Usuario);
        var equipe = await fabrica.Contas.CriarAsync(Papel.Equipe);
        // Segunda-feira, 10h–11h em São Paulo: a B (só terça) não comporta; a C é da Equipe.
        var inicio = NoParque(15, 10);
        var fim = NoParque(15, 11);

        using var doUsuario = await c.Auxiliar.ClienteAsync(usuario);
        using var daEquipe = await c.Auxiliar.ClienteAsync(equipe);

        Assert.Equal([c.Livre, c.ComJanelaQueComporta], await DisponibilidadeAsync(doUsuario, c.TipoId, inicio, fim));
        Assert.Equal([c.Livre, c.DaEquipe, c.ComJanelaQueComporta], await DisponibilidadeAsync(daEquipe, c.TipoId, inicio, fim));
        // Na terça, a B comporta e a D não.
        Assert.Equal(
            [c.Livre, c.ForaDaJanela],
            await DisponibilidadeAsync(doUsuario, c.TipoId, inicio.AddDays(1), fim.AddDays(1)));
    }

    [Fact]
    public async Task O_409_lista_so_as_maquinas_livres_que_a_pessoa_pode_reservar_naquele_horario()
    {
        await using var fabrica = await NovaFabricaAsync();
        var c = await TipoComQuatroMaquinasAsync(fabrica);
        var dona = await c.Auxiliar.PessoaTreinadaAsync(c.TipoId, Papel.Equipe);
        var usuario = await c.Auxiliar.PessoaTreinadaAsync(c.TipoId);
        var inicio = NoParque(15, 10);
        var fim = NoParque(15, 11);
        using (var cliente = await c.Auxiliar.ClienteAsync(dona))
        {
            Assert.Equal(HttpStatusCode.Created, (await ReservarAsync(cliente, c.Livre, inicio, fim)).StatusCode);
        }

        using var doUsuario = await c.Auxiliar.ClienteAsync(usuario);
        var paraOUsuario = await MaquinasLivresDoConflitoAsync(await ReservarAsync(doUsuario, c.Livre, inicio, fim));
        var outraEquipe = await c.Auxiliar.PessoaTreinadaAsync(c.TipoId, Papel.Equipe);
        using var daEquipe = await c.Auxiliar.ClienteAsync(outraEquipe);
        var paraAEquipe = await MaquinasLivresDoConflitoAsync(await ReservarAsync(daEquipe, c.Livre, inicio, fim));

        // O Usuário: sem a B (fora da janela) e sem a C (acima do papel). A Equipe: só sem a B.
        Assert.Equal([c.ComJanelaQueComporta], paraOUsuario);
        Assert.Equal([c.DaEquipe, c.ComJanelaQueComporta], paraAEquipe);
    }

    // ---- A trava 2 da desmarcação ----

    /// <summary>
    /// A Ana reserva a máquina A (10h–11h de segunda); a Equipe ou a Coordenação pede uma demanda no mesmo horário, com motivo.
    /// Devolve o código e o detalhe da resposta, e a situação da reserva da Ana depois.
    /// </summary>
    private async Task<(HttpStatusCode Codigo, string Detalhe, SituacaoDaReserva SituacaoDaAna)> DesmarcarAsync(
        string papelMinimoDaOutra, object? janelaDaOutra)
    {
        await using var fabrica = await NovaFabricaAsync();
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync();
        var maquina = await auxiliar.CriarMaquinaAsync(tipo.Id, prefixo: "A pedida");
        await auxiliar.CriarMaquinaAsync(tipo.Id, prefixo: "B outra", papelMinimo: papelMinimoDaOutra, janela: janelaDaOutra);
        var ana = await auxiliar.PessoaTreinadaAsync(tipo.Id);
        var equipe = await auxiliar.PessoaTreinadaAsync(tipo.Id, Papel.Equipe);
        var inicio = NoParque(15, 10);
        var fim = NoParque(15, 11);

        using var daAna = await auxiliar.ClienteAsync(ana);
        var reserva = await ReservarOkAsync(daAna, maquina.Id, inicio, fim);
        using var daEquipe = await auxiliar.ClienteAsync(equipe);
        var resposta = await ReservarAsync(
            daEquipe, maquina.Id, inicio, fim, "DemandaDoParque", solicitante: "Prof. Daniel", motivoDesmarcacao: "Aula de demonstração.");
        var detalhe = resposta.StatusCode == HttpStatusCode.Created ? "" : await DetalheAsync(resposta);

        var depois = await Json.LerAsync<ReservaMakerspace.Contratos.Reservas.ReservaResposta>(
            await daAna.GetAsync($"/reservas/{reserva.Id}", TestContext.Current.CancellationToken));
        return (resposta.StatusCode, detalhe, depois.Situacao);
    }

    [Fact]
    public async Task Com_outra_maquina_livre_e_comum_a_desmarcacao_e_recusada_pela_trava_2()
    {
        var (codigo, detalhe, situacaoDaAna) = await DesmarcarAsync("Usuario", janelaDaOutra: null);

        Assert.Equal(HttpStatusCode.Conflict, codigo);
        Assert.Contains("Reserve-a em vez de desmarcar", detalhe);
        Assert.Equal(SituacaoDaReserva.Ativa, situacaoDaAna);
    }

    [Fact]
    public async Task A_desmarcacao_e_aceita_quando_a_outra_maquina_do_tipo_esta_fora_da_janela()
    {
        var (codigo, _, situacaoDaAna) = await DesmarcarAsync("Usuario", Janela(["Tuesday"], "08:00", "17:00"));

        Assert.Equal(HttpStatusCode.Created, codigo);
        Assert.Equal(SituacaoDaReserva.CanceladaPelaEquipe, situacaoDaAna);
    }

    [Fact]
    public async Task A_desmarcacao_e_aceita_quando_a_outra_maquina_do_tipo_esta_acima_do_papel_de_quem_pede()
    {
        // A outra máquina é só da Coordenação, e quem pede a demanda é da Equipe: ela não é "outra máquina livre".
        var (codigo, _, situacaoDaAna) = await DesmarcarAsync("Coordenacao", janelaDaOutra: null);

        Assert.Equal(HttpStatusCode.Created, codigo);
        Assert.Equal(SituacaoDaReserva.CanceladaPelaEquipe, situacaoDaAna);
    }
}
