using System.Net;
using System.Net.Http.Json;
using System.Text;
using Npgsql;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;
using static ReservaMakerspace.Testes.Integracao.AuxiliarDeReservas;

namespace ReservaMakerspace.Testes.Integracao;

/// <summary>
/// O cadastro de máquinas e itens do 1.12: o tipo que dispensa o treinamento, o papel mínimo e a janela de disponibilidade
/// (plano do 1.12, decisões 1, 2, 3, 7, 8 e 9). As regras de reserva e de máquinas livres, com o relógio falso, estão em
/// <see cref="MaquinasEItensComRelogioTests"/>.
/// </summary>
[Collection(ApiCollection.Nome)]
public class MaquinasEItensTests(FabricaDaApi fabrica)
{
    private static string NovoNome(string prefixo = "Item") => $"{prefixo} {Guid.NewGuid():N}";

    private async Task<HttpClient> ClienteDaCoordenacaoAsync() =>
        fabrica.Contas.ClienteCom((await fabrica.Contas.CoordenacaoInicialAsync()).Token);

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, HttpMethod metodo, string rota, string json)
    {
        using var pedido = new HttpRequestMessage(metodo, rota)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        return await cliente.SendAsync(pedido, TestContext.Current.CancellationToken);
    }

    // ---- O tipo que dispensa o treinamento ----

    [Fact]
    public async Task Tipo_sem_exigeTreinamento_no_corpo_responde_400_no_post_e_no_put()
    {
        using var cliente = await ClienteDaCoordenacaoAsync();
        var tipo = await new AuxiliarDeReservas(fabrica.Contas).CriarTipoAsync();

        var post = await EnviarAsync(
            cliente, HttpMethod.Post, "/tipos-de-equipamento",
            $$"""{"nome":"{{NovoNome("Tipo")}}","duracaoMaximaPessoalMinutos":120}""");
        var put = await EnviarAsync(
            cliente, HttpMethod.Put, $"/tipos-de-equipamento/{tipo.Id}",
            $$"""{"nome":"{{NovoNome("Tipo")}}","duracaoMaximaPessoalMinutos":120}""");

        foreach (var resposta in new[] { post, put })
        {
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            using var corpo = await Json.DocumentoAsync(resposta);
            Assert.Equal(
                "Informe se o tipo exige treinamento.",
                corpo.RootElement.GetProperty("errors").GetProperty("exigeTreinamento")[0].GetString());
        }
    }

    [Fact]
    public async Task Tipo_que_nao_exige_treinamento_e_criado_lido_e_alterado_com_o_valor_certo()
    {
        using var cliente = await ClienteDaCoordenacaoAsync();
        var ct = TestContext.Current.CancellationToken;

        var criado = await new AuxiliarDeReservas(fabrica.Contas).CriarTipoAsync(exigeTreinamento: false);

        Assert.False(criado.ExigeTreinamento);
        var lido = await Json.LerAsync<TipoDeEquipamentoResposta>(await cliente.GetAsync($"/tipos-de-equipamento/{criado.Id}", ct));
        Assert.False(lido.ExigeTreinamento);

        var alterado = await cliente.PutAsJsonAsync(
            $"/tipos-de-equipamento/{criado.Id}",
            new { nome = criado.Nome, duracaoMaximaPessoalMinutos = 120, exigeTreinamento = true },
            ct);
        Assert.Equal(HttpStatusCode.OK, alterado.StatusCode);
        Assert.True((await Json.LerAsync<TipoDeEquipamentoResposta>(alterado)).ExigeTreinamento);
        var lidoDeNovo = await Json.LerAsync<TipoDeEquipamentoResposta>(await cliente.GetAsync($"/tipos-de-equipamento/{criado.Id}", ct));
        Assert.True(lidoDeNovo.ExigeTreinamento);
    }

    // ---- O papel mínimo e a janela no cadastro ----

    [Fact]
    public async Task Maquina_com_janela_e_papel_e_criada_lida_e_a_janela_sai_no_formato_da_decisao_8()
    {
        using var cliente = await ClienteDaCoordenacaoAsync();
        var ct = TestContext.Current.CancellationToken;
        var tipo = await new AuxiliarDeReservas(fabrica.Contas).CriarTipoAsync();

        // Os dias fora de ordem: a resposta os devolve na ordem do DayOfWeek.
        var criada = await new AuxiliarDeReservas(fabrica.Contas).CriarMaquinaAsync(
            tipo.Id, papelMinimo: "Equipe", janela: Janela(["Friday", "Monday", "Wednesday"], "08:00", "17:30"));

        Assert.Equal(Papel.Equipe, criada.PapelMinimo);
        Assert.Equal(
            new JanelaResposta([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], new TimeOnly(8, 0), new TimeOnly(17, 30)),
            criada.Janela,
            new ComparadorDeJanela());

        // O JSON cru: o dia em inglês, o horário em "HH:mm", sem segundos.
        var cru = await cliente.GetAsync($"/equipamentos/{criada.Id}", ct);
        using var corpo = await Json.DocumentoAsync(cru);
        var janela = corpo.RootElement.GetProperty("janela");
        Assert.Equal("Monday", janela.GetProperty("dias")[0].GetString());
        Assert.Equal("08:00", janela.GetProperty("abreAs").GetString());
        Assert.Equal("17:30", janela.GetProperty("fechaAs").GetString());
        Assert.Equal("Equipe", corpo.RootElement.GetProperty("papelMinimo").GetString());

        // A lista traz o mesmo.
        var lista = await Json.LerAsync<List<EquipamentoResposta>>(await cliente.GetAsync("/equipamentos", ct));
        var naLista = Assert.Single(lista, m => m.Id == criada.Id);
        Assert.Equal(Papel.Equipe, naLista.PapelMinimo);
        Assert.NotNull(naLista.Janela);
    }

    [Fact]
    public async Task Maquina_sem_janela_responde_janela_nula_e_o_put_tira_a_janela_que_havia()
    {
        using var cliente = await ClienteDaCoordenacaoAsync();
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync();
        var comJanela = await auxiliar.CriarMaquinaAsync(
            tipo.Id, janela: Janela(["Monday"], "08:00", "17:00"));
        Assert.NotNull(comJanela.Janela);

        var resposta = await cliente.PutAsJsonAsync(
            $"/equipamentos/{comJanela.Id}",
            new { nome = comJanela.Nome, tipoId = tipo.Id, ativo = true, papelMinimo = "Usuario", janela = (object?)null },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Null((await Json.LerAsync<EquipamentoResposta>(resposta)).Janela);
        var lida = await Json.LerAsync<EquipamentoResposta>(
            await cliente.GetAsync($"/equipamentos/{comJanela.Id}", TestContext.Current.CancellationToken));
        Assert.Null(lida.Janela);
        Assert.Equal(Papel.Usuario, lida.PapelMinimo);
    }

    [Theory]
    [InlineData("POST", """ "ativo":true""", "papelMinimo")]
    [InlineData("PUT", """ "ativo":true""", "papelMinimo")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Professor" """, "papelMinimo")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":[],"abreAs":"08:00","fechaAs":"17:00"}""", "janela.dias")]
    [InlineData("PUT", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":[],"abreAs":"08:00","fechaAs":"17:00"}""", "janela.dias")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"abreAs":"08:00","fechaAs":"17:00"}""", "janela.dias")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday","Monday"],"abreAs":"08:00","fechaAs":"17:00"}""", "janela.dias")]
    [InlineData("PUT", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday","Monday"],"abreAs":"08:00","fechaAs":"17:00"}""", "janela.dias")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Segunda"],"abreAs":"08:00","fechaAs":"17:00"}""", "janela.dias")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"fechaAs":"17:00"}""", "janela.abreAs")]
    [InlineData("PUT", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"fechaAs":"17:00"}""", "janela.abreAs")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"abreAs":"08:00"}""", "janela.fechaAs")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"abreAs":"08:00","fechaAs":null}""", "janela.fechaAs")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"abreAs":"17:00","fechaAs":"08:00"}""", "janela.fechaAs")]
    [InlineData("PUT", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"abreAs":"17:00","fechaAs":"08:00"}""", "janela.fechaAs")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"abreAs":"08:00","fechaAs":"08:00"}""", "janela.fechaAs")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"abreAs":"08:00:30","fechaAs":"17:00"}""", "janela.abreAs")]
    [InlineData("PUT", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"abreAs":"08:00","fechaAs":"17:00:00"}""", "janela.fechaAs")]
    [InlineData("POST", """ "ativo":true,"papelMinimo":"Usuario","janela":{"dias":["Monday"],"abreAs":"8:00","fechaAs":"17:00"}""", "janela.abreAs")]
    public async Task Corpo_invalido_da_maquina_responde_400_com_o_erro_no_campo(string metodo, string trecho, string campo)
    {
        using var cliente = await ClienteDaCoordenacaoAsync();
        var tipo = await new AuxiliarDeReservas(fabrica.Contas).CriarTipoAsync();
        var maquina = await new AuxiliarDeReservas(fabrica.Contas).CriarMaquinaAsync(tipo.Id);
        var rota = metodo == "POST" ? "/equipamentos" : $"/equipamentos/{maquina.Id}";
        var json = $$"""{"nome":"{{NovoNome()}}","tipoId":"{{tipo.Id}}",{{trecho}}}""";

        var resposta = await EnviarAsync(cliente, new HttpMethod(metodo), rota, json);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        using var corpo = await Json.DocumentoAsync(resposta);
        var erros = corpo.RootElement.GetProperty("errors");
        // Um valor que o JSON não aceita (enum, horário) vem com o caminho do JSON ("$.janela.abreAs"); os de validação, sem o "$.".
        Assert.True(
            erros.EnumerateObject().Any(e =>
                string.Equals(e.Name, campo, StringComparison.OrdinalIgnoreCase)
                || string.Equals(e.Name, "$." + campo, StringComparison.OrdinalIgnoreCase)
                || e.Name.StartsWith("$." + campo + "[", StringComparison.OrdinalIgnoreCase)),
            $"Esperava um erro em '{campo}', mas os campos com erro foram: "
            + string.Join(", ", erros.EnumerateObject().Select(e => e.Name)));
    }

    // ---- Alterar não mexe nas reservas já feitas (decisão 7) ----

    [Fact]
    public async Task Mudar_a_janela_o_papel_e_o_exige_treinamento_com_reservas_futuras_responde_200_e_nao_toca_nas_reservas()
    {
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        using var coordenacao = await ClienteDaCoordenacaoAsync();
        var ct = TestContext.Current.CancellationToken;
        var tipo = await auxiliar.CriarTipoAsync();
        var maquina = await auxiliar.CriarMaquinaAsync(tipo.Id);
        var pessoa = await auxiliar.PessoaTreinadaAsync(tipo.Id);
        using var daPessoa = await auxiliar.ClienteAsync(pessoa);
        var inicio = Daqui(TimeSpan.FromDays(1));
        var reserva = await ReservarOkAsync(daPessoa, maquina.Id, inicio, inicio.AddHours(1));

        // Uma janela de domingo, 1 min de largura, que a reserva já feita não cabe; e o papel Coordenação, que a dona não alcança.
        var alterada = await coordenacao.PutAsJsonAsync(
            $"/equipamentos/{maquina.Id}",
            new
            {
                nome = maquina.Nome,
                tipoId = tipo.Id,
                ativo = true,
                papelMinimo = "Coordenacao",
                janela = Janela(["Sunday"], "03:00", "03:01"),
            },
            ct);
        var tipoAlterado = await coordenacao.PutAsJsonAsync(
            $"/tipos-de-equipamento/{tipo.Id}",
            new { nome = tipo.Nome, duracaoMaximaPessoalMinutos = 120, exigeTreinamento = false },
            ct);

        Assert.Equal(HttpStatusCode.OK, alterada.StatusCode);
        Assert.Equal(HttpStatusCode.OK, tipoAlterado.StatusCode);
        var depois = await Json.LerAsync<ReservaResposta>(await daPessoa.GetAsync($"/reservas/{reserva.Id}", ct));
        Assert.Equal(SituacaoDaReserva.Ativa, depois.Situacao);
        Assert.Equal(reserva.Inicio, depois.Inicio);
        Assert.Equal(reserva.Fim, depois.Fim);
    }

    // ---- O CHECK da janela, por SQL direto (decisão 9) ----

    private async Task<Guid> NovaMaquinaAsync()
    {
        var auxiliar = new AuxiliarDeReservas(fabrica.Contas);
        var tipo = await auxiliar.CriarTipoAsync();
        return (await auxiliar.CriarMaquinaAsync(tipo.Id)).Id;
    }

    private async Task<PostgresException> RecusaDoCheckAsync(Guid maquinaId, string novosValores)
    {
        await using var fonte = NpgsqlDataSource.Create(fabrica.ConnectionString);
        await using var comando = fonte.CreateCommand($"UPDATE equipamentos SET {novosValores} WHERE id = $1");
        comando.Parameters.AddWithValue(maquinaId);
        return await Assert.ThrowsAsync<PostgresException>(() => comando.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("dias_disponiveis = '{1}'")]
    [InlineData("dias_disponiveis = '{1}', abre_as = '08:00'")]
    [InlineData("abre_as = '08:00', fecha_as = '17:00'")]
    [InlineData("dias_disponiveis = '{}', abre_as = '08:00', fecha_as = '17:00'")]
    [InlineData("dias_disponiveis = '{1}', abre_as = '17:00', fecha_as = '08:00'")]
    [InlineData("dias_disponiveis = '{1}', abre_as = '08:00', fecha_as = '08:00'")]
    public async Task O_check_do_banco_recusa_janela_incompleta_ou_invertida(string novosValores)
    {
        var maquina = await NovaMaquinaAsync();

        var erro = await RecusaDoCheckAsync(maquina, novosValores);

        Assert.Equal(PostgresErrorCodes.CheckViolation, erro.SqlState);
        Assert.Equal(MakerspaceCheck, erro.ConstraintName);
    }

    private const string MakerspaceCheck = "ck_equipamentos_janela";

    [Fact]
    public async Task O_check_do_banco_aceita_a_janela_completa_e_a_ausencia_dela()
    {
        var maquina = await NovaMaquinaAsync();
        await using var fonte = NpgsqlDataSource.Create(fabrica.ConnectionString);

        await using (var comando = fonte.CreateCommand(
            "UPDATE equipamentos SET dias_disponiveis = '{1,3}', abre_as = '08:00', fecha_as = '17:00' WHERE id = $1"))
        {
            comando.Parameters.AddWithValue(maquina);
            Assert.Equal(1, await comando.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        }

        await using (var comando = fonte.CreateCommand(
            "UPDATE equipamentos SET dias_disponiveis = NULL, abre_as = NULL, fecha_as = NULL WHERE id = $1"))
        {
            comando.Parameters.AddWithValue(maquina);
            Assert.Equal(1, await comando.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        }
    }
}

/// <summary>Compara duas janelas pelo conteúdo: a lista de dias é por referência no record.</summary>
internal sealed class ComparadorDeJanela : IEqualityComparer<JanelaResposta?>
{
    public bool Equals(JanelaResposta? a, JanelaResposta? b) =>
        a is null || b is null
            ? a is null && b is null
            : a.Dias.SequenceEqual(b.Dias) && a.AbreAs == b.AbreAs && a.FechaAs == b.FechaAs;

    public int GetHashCode(JanelaResposta? janela) => janela?.AbreAs.GetHashCode() ?? 0;
}
