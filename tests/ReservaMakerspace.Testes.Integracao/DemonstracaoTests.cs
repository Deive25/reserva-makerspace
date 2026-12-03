using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Npgsql;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Testes.Integracao;

/// <summary>
/// O modo demonstração e o limite de tentativas (plano do 1.11, decisões 2 a 7). A redefinição apaga TODAS as tabelas,
/// então estes testes não usam o banco compartilhado da <see cref="ApiCollection"/>: cada teste tem um banco novo,
/// num container da classe.
/// </summary>
public class DemonstracaoTests(BancosDeTeste bancos) : IClassFixture<BancosDeTeste>
{
    private const string EmailDaAna = "aluna@makerspace.example";
    private const string EmailDoBeto = "bolsista@makerspace.example";
    private const string EmailDaCarla = "coordenadora@makerspace.example";
    private const string TotalDoHistorico = "SELECT count(*) FROM \"__EFMigrationsHistory\"";

    private static FabricaSemBanco FabricaDemo(string connectionString, bool demo = true) =>
        new(ConfiguracaoDeTeste.Para(connectionString, ConfiguracaoDeTeste.NovaChave(), modoDemonstracao: demo));

    private static FabricaSemBanco FabricaComLimite(string connectionString, int limite, int janelaEmSegundos, string? origem = null)
    {
        var configuracao = ConfiguracaoDeTeste.Para(
            connectionString,
            ConfiguracaoDeTeste.NovaChave(),
            modoDemonstracao: true,
            limiteDeTentativas: limite,
            janelaDoLimiteEmSegundos: janelaEmSegundos);
        if (origem is not null)
        {
            configuracao["Cors:Origens:0"] = origem;
        }

        return new FabricaSemBanco(configuracao);
    }

    private static Task<long> ContarAsync(string connectionString, string consulta) =>
        BancosDeTeste.ContarAsync(connectionString, consulta);

    private static async Task<RespostaDeLogin> EntrarNaDemoAsync(HttpClient cliente, Papel papel)
    {
        var resposta = await cliente.PostAsJsonAsync(
            "/auth/demo", new { papel = papel.ToString() }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await Json.LerAsync<RespostaDeLogin>(resposta);
    }

    private static HttpClient ClienteCom(FabricaSemBanco fabrica, string token)
    {
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    private static async Task<Guid> IdDaMaquinaAsync(string connectionString, string nome)
    {
        await using var fonte = NpgsqlDataSource.Create(connectionString);
        await using var comando = fonte.CreateCommand($"SELECT id FROM equipamentos WHERE nome = '{nome}'");
        return (Guid)(await comando.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    // ---- Redefinição (decisão 3) e pessoas sem senha (decisão 4) ----

    [Fact]
    public async Task A_subida_no_modo_apaga_uma_reserva_criada_e_uma_conta_cadastrada_e_recria_os_exemplos()
    {
        var connectionString = await bancos.NovoBancoAsync();
        long historico;
        await using (var primeira = FabricaDemo(connectionString))
        {
            using var cliente = primeira.CreateClient();
            var beto = await EntrarNaDemoAsync(cliente, Papel.Equipe);
            await new AuxiliarDeContas(primeira, "", "").CadastrarAsync(AuxiliarDeContas.NovoEmail(), AuxiliarDeContas.NovaSenha());

            // Uma reserva nova do Beto, numa máquina e num dia sem exemplo.
            var maquinaId = await IdDaMaquinaAsync(connectionString, "Impressora FDM 3");
            var inicio = DateTimeOffset.UtcNow.AddDays(10);
            using var comoBeto = ClienteCom(primeira, beto.Token);
            var reserva = await AuxiliarDeReservas.ReservarAsync(
                comoBeto, maquinaId, inicio, inicio.AddHours(1), "DemandaDoParque");
            Assert.Equal(HttpStatusCode.Created, reserva.StatusCode);

            Assert.Equal(4, await ContarAsync(connectionString, "SELECT count(*) FROM usuarios"));
            Assert.Equal(10, await ContarAsync(connectionString, "SELECT count(*) FROM reservas"));
            historico = await ContarAsync(connectionString, TotalDoHistorico);
        }

        await using var segunda = FabricaDemo(connectionString);
        using var outroCliente = segunda.CreateClient();

        // Só os exemplos voltam: as 3 pessoas e as 9 reservas. O histórico das migrações segue intacto.
        Assert.Equal(3, await ContarAsync(connectionString, "SELECT count(*) FROM usuarios"));
        Assert.Equal(9, await ContarAsync(connectionString, "SELECT count(*) FROM reservas"));
        Assert.Equal(0, await ContarAsync(connectionString, "SELECT count(*) FROM usuarios WHERE email LIKE '%@teste.example'"));
        Assert.Equal(5, await ContarAsync(connectionString, "SELECT count(*) FROM tipos_de_equipamento"));
        Assert.True(historico > 0);
        Assert.Equal(historico, await ContarAsync(connectionString, TotalDoHistorico));
    }

    [Fact]
    public async Task Sem_o_modo_a_subida_nunca_redefine_o_banco()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var email = AuxiliarDeContas.NovoEmail();
        await using (var primeira = FabricaDemo(connectionString))
        {
            using var cliente = primeira.CreateClient();
            await new AuxiliarDeContas(primeira, "", "").CadastrarAsync(email, AuxiliarDeContas.NovaSenha());
        }

        await using var segunda = FabricaDemo(connectionString, demo: false);
        using var outroCliente = segunda.CreateClient();

        Assert.Equal(1, await ContarAsync(connectionString, $"SELECT count(*) FROM usuarios WHERE email = '{email}'"));
        Assert.Equal(9, await ContarAsync(connectionString, "SELECT count(*) FROM reservas"));
    }

    [Fact]
    public async Task No_modo_as_tres_pessoas_nascem_sem_senha_e_o_login_comum_recusa_qualquer_uma()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = FabricaDemo(connectionString);
        using var cliente = fabrica.CreateClient();

        Assert.Equal(3, await ContarAsync(connectionString, "SELECT count(*) FROM usuarios WHERE password_hash IS NULL"));
        foreach (var email in new[] { EmailDaAna, EmailDoBeto, EmailDaCarla })
        {
            var resposta = await cliente.PostAsJsonAsync(
                "/auth/login", new { email, senha = "qualquer-senha-de-teste" }, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        }
    }

    // ---- POST /auth/demo (decisão 5) ----

    [Theory]
    [InlineData(Papel.Usuario, EmailDaAna)]
    [InlineData(Papel.Equipe, EmailDoBeto)]
    [InlineData(Papel.Coordenacao, EmailDaCarla)]
    public async Task Demo_entra_na_conta_de_exemplo_do_papel_e_o_me_confirma(Papel papel, string email)
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = FabricaDemo(connectionString);
        using var cliente = fabrica.CreateClient();

        var login = await EntrarNaDemoAsync(cliente, papel);

        Assert.Equal(email, login.Usuario.Email);
        Assert.Equal(papel, login.Usuario.Papel);
        Assert.True(login.ExpiraEm > DateTimeOffset.UtcNow);
        using var autenticado = ClienteCom(fabrica, login.Token);
        var me = await autenticado.GetAsync("/me", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var eu = await Json.LerAsync<UsuarioResposta>(me);
        Assert.Equal(papel, eu.Papel);
        Assert.Equal(email, eu.Email);
    }

    [Fact]
    public async Task Demo_sem_o_modo_responde_404_mesmo_com_o_corpo_invalido()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = FabricaDemo(connectionString, demo: false);
        using var cliente = fabrica.CreateClient();

        var valido = await cliente.PostAsJsonAsync("/auth/demo", new { papel = "Usuario" }, TestContext.Current.CancellationToken);
        var invalido = await cliente.PostAsJsonAsync("/auth/demo", new { papel = "Admin" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, valido.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, invalido.StatusCode);
    }

    [Theory]
    [InlineData("{ \"papel\": \"Admin\" }")]
    [InlineData("{ \"papel\": 1 }")]
    [InlineData("{ \"papel\": null }")]
    [InlineData("{}")]
    public async Task Demo_com_o_papel_invalido_ou_ausente_responde_400(string corpo)
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = FabricaDemo(connectionString);
        using var cliente = fabrica.CreateClient();

        var resposta = await cliente.PostAsync(
            "/auth/demo",
            new StringContent(corpo, Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    // ---- A trava do papel (decisão 6) ----

    [Fact]
    public async Task No_modo_mudar_o_papel_de_qualquer_das_tres_contas_responde_422()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = FabricaDemo(connectionString);
        using var cliente = fabrica.CreateClient();
        var carla = await EntrarNaDemoAsync(cliente, Papel.Coordenacao);
        using var comoCarla = ClienteCom(fabrica, carla.Token);
        var contas = await Json.LerAsync<List<UsuarioResposta>>(
            await comoCarla.GetAsync("/usuarios", TestContext.Current.CancellationToken));

        foreach (var email in new[] { EmailDaAna, EmailDoBeto, EmailDaCarla })
        {
            var alvo = contas.Single(c => c.Email == email);

            // Vale também para a própria Carla e para um papel que a pessoa já tem.
            var resposta = await comoCarla.PutAsJsonAsync(
                $"/usuarios/{alvo.Id}/papel",
                new { papel = alvo.Papel == Papel.Equipe ? "Usuario" : "Equipe" },
                TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
            using var corpo = await Json.DocumentoAsync(resposta);
            Assert.Equal("As contas de demonstração não mudam de papel.", corpo.RootElement.GetProperty("detail").GetString());
            Assert.Equal("Regra de negócio violada", corpo.RootElement.GetProperty("title").GetString());
        }

        Assert.Equal(1, await ContarAsync(connectionString, $"SELECT count(*) FROM usuarios WHERE email = '{EmailDoBeto}' AND papel = 'Equipe'"));
    }

    [Fact]
    public async Task No_modo_o_papel_de_uma_conta_comum_muda_normalmente()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = FabricaDemo(connectionString);
        using var cliente = fabrica.CreateClient();
        var carla = await EntrarNaDemoAsync(cliente, Papel.Coordenacao);
        var comum = await new AuxiliarDeContas(fabrica, "", "")
            .CadastrarAsync(AuxiliarDeContas.NovoEmail(), AuxiliarDeContas.NovaSenha());
        using var comoCarla = ClienteCom(fabrica, carla.Token);

        var resposta = await comoCarla.PutAsJsonAsync(
            $"/usuarios/{comum.Id}/papel", new { papel = "Equipe" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(Papel.Equipe, (await Json.LerAsync<UsuarioResposta>(resposta)).Papel);
    }

    [Fact]
    public async Task Fora_do_modo_a_trava_nao_existe_e_o_papel_de_uma_pessoa_de_exemplo_muda()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using var fabrica = new FabricaSemBanco(ConfiguracaoDeTeste.Para(
            connectionString, ConfiguracaoDeTeste.NovaChave(), aplicarDadosDeExemplo: true, senhaDeExemplo: senha));
        var contas = new AuxiliarDeContas(fabrica, "", "");
        using var comoCarla = contas.ClienteCom(await contas.EntrarAsync(EmailDaCarla, senha));
        var usuarios = await Json.LerAsync<List<UsuarioResposta>>(
            await comoCarla.GetAsync("/usuarios", TestContext.Current.CancellationToken));
        var beto = usuarios.Single(u => u.Email == EmailDoBeto);

        var resposta = await comoCarla.PutAsJsonAsync(
            $"/usuarios/{beto.Id}/papel", new { papel = "Usuario" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    // ---- O limite de tentativas (decisão 7) ----

    [Fact]
    public async Task O_429_sai_com_retry_after_e_o_titulo_em_portugues_e_a_janela_libera_de_novo()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = FabricaComLimite(connectionString, limite: 3, janelaEmSegundos: 2);
        using var cliente = fabrica.CreateClient();

        // Os três pedidos da janela passam (o login errado dá 401 e conta do mesmo jeito).
        for (var i = 0; i < 3; i++)
        {
            var passou = await cliente.PostAsJsonAsync(
                "/auth/login", new { email = "ninguem@teste.example", senha = "x" }, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, passou.StatusCode);
        }

        var barrado = await cliente.PostAsJsonAsync(
            "/auth/login", new { email = "ninguem@teste.example", senha = "x" }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.TooManyRequests, barrado.StatusCode);
        var retryAfter = Assert.Single(barrado.Headers.GetValues("Retry-After"));
        Assert.InRange(int.Parse(retryAfter, CultureInfo.InvariantCulture), 1, 2);
        using var corpo = await Json.DocumentoAsync(barrado);
        Assert.Equal("Muitas tentativas", corpo.RootElement.GetProperty("title").GetString());
        Assert.Equal(429, corpo.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("application/problem+json", barrado.Content.Headers.ContentType?.MediaType);

        // O mesmo IP vale para as três rotas: o cadastro e a demonstração caem na mesma janela.
        var cadastro = await cliente.PostAsJsonAsync(
            "/auth/cadastro",
            new { nome = "X", email = AuxiliarDeContas.NovoEmail(), senha = AuxiliarDeContas.NovaSenha() },
            TestContext.Current.CancellationToken);
        var demo = await cliente.PostAsJsonAsync("/auth/demo", new { papel = "Usuario" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, cadastro.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, demo.StatusCode);

        // As outras rotas ficam fora do limite.
        var vivo = await cliente.GetAsync("/saude/vivo", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, vivo.StatusCode);

        // A janela fecha e o IP volta a passar.
        var liberado = await EsperarAteLiberarAsync(cliente);
        Assert.Equal(HttpStatusCode.OK, liberado.StatusCode);
    }

    private static async Task<HttpResponseMessage> EsperarAteLiberarAsync(HttpClient cliente)
    {
        var limite = DateTimeOffset.UtcNow.AddSeconds(15);
        while (true)
        {
            var resposta = await cliente.PostAsJsonAsync(
                "/auth/demo", new { papel = "Usuario" }, TestContext.Current.CancellationToken);
            if (resposta.StatusCode != HttpStatusCode.TooManyRequests || DateTimeOffset.UtcNow > limite)
            {
                return resposta;
            }

            await Task.Delay(300, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task O_429_leva_os_cabecalhos_de_CORS_para_o_navegador_mostrar_o_erro()
    {
        const string origem = "https://web.makerspace.example";
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = FabricaComLimite(connectionString, limite: 1, janelaEmSegundos: 60, origem);
        using var cliente = fabrica.CreateClient();

        static HttpRequestMessage Pedido()
        {
            var pedido = new HttpRequestMessage(HttpMethod.Post, "/auth/login")
            {
                Content = JsonContent.Create(new { email = "ninguem@teste.example", senha = "x" }),
            };
            pedido.Headers.Add("Origin", origem);
            return pedido;
        }

        await cliente.SendAsync(Pedido(), TestContext.Current.CancellationToken);
        var barrado = await cliente.SendAsync(Pedido(), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.TooManyRequests, barrado.StatusCode);
        Assert.Equal(origem, Assert.Single(barrado.Headers.GetValues("Access-Control-Allow-Origin")));
    }
}
