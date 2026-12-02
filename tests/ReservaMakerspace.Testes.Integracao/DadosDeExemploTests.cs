using Npgsql;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Contratos.Treinamentos;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Testes.Integracao;

public class DadosDeExemploTests(BancosDeTeste bancos) : IClassFixture<BancosDeTeste>
{
    private const string TotalDeTipos = "SELECT count(*) FROM tipos_de_equipamento";
    private const string TotalDeMaquinas = "SELECT count(*) FROM equipamentos";
    private const string TotalDeInativas = "SELECT count(*) FROM equipamentos WHERE NOT ativo";
    private const string TotalDeUsuarios = "SELECT count(*) FROM usuarios";
    private const string TotalDeTreinamentos = "SELECT count(*) FROM treinamentos";

    private const string EmailDaAna = "aluna@makerspace.example";
    private const string EmailDoBeto = "bolsista@makerspace.example";
    private const string EmailDaCarla = "coordenadora@makerspace.example";

    private static FabricaSemBanco Fabrica(string connectionString, bool aplicar = true, string? senha = null) =>
        new(ConfiguracaoDeTeste.Para(
            connectionString,
            ConfiguracaoDeTeste.NovaChave(),
            aplicarDadosDeExemplo: aplicar,
            senhaDeExemplo: senha));

    private static Task<long> ContarAsync(string connectionString, string consulta) =>
        BancosDeTeste.ContarAsync(connectionString, consulta);

    private static async Task ExecutarAsync(string connectionString, string comando)
    {
        await using var fonte = NpgsqlDataSource.Create(connectionString);
        await using var cmd = fonte.CreateCommand(comando);
        await cmd.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Com_a_opcao_e_a_senha_cria_tipos_maquinas_e_as_tres_pessoas_que_conseguem_entrar()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using var fabrica = Fabrica(connectionString, senha: senha);
        var contas = new AuxiliarDeContas(fabrica, "", "");

        using var cliente = fabrica.CreateClient();

        Assert.Equal(5, await ContarAsync(connectionString, TotalDeTipos));
        Assert.Equal(8, await ContarAsync(connectionString, TotalDeMaquinas));
        Assert.Equal(1, await ContarAsync(connectionString, TotalDeInativas));
        Assert.Equal(
            1,
            await ContarAsync(
                connectionString,
                "SELECT count(*) FROM equipamentos WHERE NOT ativo AND nome = 'Scanner 3D'"));
        Assert.Equal(3, await ContarAsync(connectionString, TotalDeUsuarios));
        Assert.Equal(1, await ContarAsync(connectionString, PessoaComPapel(EmailDaAna, "Usuario")));
        Assert.Equal(1, await ContarAsync(connectionString, PessoaComPapel(EmailDoBeto, "Equipe")));
        Assert.Equal(1, await ContarAsync(connectionString, PessoaComPapel(EmailDaCarla, "Coordenacao")));
        foreach (var email in new[] { EmailDaAna, EmailDoBeto, EmailDaCarla })
        {
            Assert.NotEmpty(await contas.EntrarAsync(email, senha));
        }
    }

    [Fact]
    public async Task Os_tipos_e_as_maquinas_tem_os_nomes_e_as_duracoes_do_plano()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = Fabrica(connectionString, senha: AuxiliarDeContas.NovaSenha());

        using var cliente = fabrica.CreateClient();

        Assert.Equal(
            1,
            await ContarAsync(
                connectionString,
                """
                SELECT count(*) FROM (
                    SELECT 1 FROM tipos_de_equipamento WHERE
                        (nome = 'Cortadora a laser' AND duracao_maxima_pessoal = interval '120 minutes') OR
                        (nome = 'Impressora 3D FDM' AND duracao_maxima_pessoal = interval '720 minutes') OR
                        (nome = 'Impressora 3D de resina' AND duracao_maxima_pessoal = interval '480 minutes') OR
                        (nome = 'Scanner 3D' AND duracao_maxima_pessoal = interval '120 minutes')
                    HAVING count(*) = 4
                ) t
                """));
        Assert.Equal(
            1,
            await ContarAsync(
                connectionString,
                """
                SELECT count(*) FROM (
                    SELECT 1 FROM equipamentos e JOIN tipos_de_equipamento t ON t.id = e.tipo_id WHERE
                        (e.nome = 'Cortadora a laser' AND t.nome = 'Cortadora a laser') OR
                        (e.nome IN ('Impressora FDM 1', 'Impressora FDM 2', 'Impressora FDM 3') AND t.nome = 'Impressora 3D FDM') OR
                        (e.nome = 'Impressora de resina' AND t.nome = 'Impressora 3D de resina') OR
                        (e.nome = 'Scanner 3D' AND t.nome = 'Scanner 3D')
                    HAVING count(*) = 6
                ) t
                """));
    }

    [Fact]
    public async Task Ao_subir_de_novo_nao_duplica_nao_devolve_o_nome_antigo_e_nao_desfaz_o_rebaixamento()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using (var primeira = Fabrica(connectionString, senha: senha))
        {
            using var cliente = primeira.CreateClient();
        }

        await ExecutarAsync(connectionString, "UPDATE equipamentos SET nome = 'Laser renomeada' WHERE nome = 'Cortadora a laser' AND tipo_id IN (SELECT id FROM tipos_de_equipamento WHERE nome = 'Cortadora a laser')");
        await ExecutarAsync(connectionString, $"UPDATE usuarios SET papel = 'Usuario' WHERE email = '{EmailDaCarla}'");

        await using var segunda = Fabrica(connectionString, senha: senha);
        using var outroCliente = segunda.CreateClient();

        Assert.Equal(5, await ContarAsync(connectionString, TotalDeTipos));
        Assert.Equal(8, await ContarAsync(connectionString, TotalDeMaquinas));
        Assert.Equal(3, await ContarAsync(connectionString, TotalDeUsuarios));
        Assert.Equal(1, await ContarAsync(connectionString, "SELECT count(*) FROM equipamentos WHERE nome = 'Laser renomeada'"));
        Assert.Equal(0, await ContarAsync(connectionString, "SELECT count(*) FROM equipamentos WHERE nome = 'Cortadora a laser'"));
        Assert.Equal(1, await ContarAsync(connectionString, PessoaComPapel(EmailDaCarla, "Usuario")));
    }

    [Fact]
    public async Task Sem_a_senha_os_tipos_e_as_maquinas_entram_e_as_pessoas_nao()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = Fabrica(connectionString, senha: null);

        using var cliente = fabrica.CreateClient();

        Assert.Equal(5, await ContarAsync(connectionString, TotalDeTipos));
        Assert.Equal(8, await ContarAsync(connectionString, TotalDeMaquinas));
        Assert.Equal(0, await ContarAsync(connectionString, TotalDeUsuarios));
    }

    [Fact]
    public async Task Com_senha_de_14_caracteres_a_subida_falha_com_a_mensagem_da_politica()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = Fabrica(connectionString, senha: new string('a', 14));

        var erro = Assert.Throws<InvalidOperationException>(() => fabrica.CreateClient());

        Assert.Contains("pessoa de exemplo", erro.Message);
        Assert.Contains("15", erro.Message);
        Assert.Equal(0, await ContarAsync(connectionString, TotalDeUsuarios));
    }

    [Fact]
    public async Task Pessoa_de_exemplo_que_ja_existe_nao_e_alterada()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senhaDela = AuxiliarDeContas.NovaSenha();
        await using (var semExemplo = Fabrica(connectionString, aplicar: false))
        {
            await new AuxiliarDeContas(semExemplo, "", "").CadastrarAsync(EmailDaAna, senhaDela);
        }

        var senhaDoExemplo = AuxiliarDeContas.NovaSenha();
        await using var fabrica = Fabrica(connectionString, senha: senhaDoExemplo);
        using var cliente = fabrica.CreateClient();
        var contas = new AuxiliarDeContas(fabrica, "", "");

        Assert.Equal(3, await ContarAsync(connectionString, TotalDeUsuarios));
        Assert.NotEmpty(await contas.EntrarAsync(EmailDaAna, senhaDela));
    }

    [Fact]
    public async Task Sem_a_opcao_o_banco_fica_sem_tipos_e_sem_as_pessoas_de_exemplo()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = Fabrica(connectionString, aplicar: false, senha: AuxiliarDeContas.NovaSenha());

        using var cliente = fabrica.CreateClient();

        Assert.Equal(0, await ContarAsync(connectionString, TotalDeTipos));
        Assert.Equal(0, await ContarAsync(connectionString, TotalDeMaquinas));
        Assert.Equal(0, await ContarAsync(connectionString, TotalDeUsuarios));
    }

    private static async Task<List<TreinamentoResposta>> MeusTreinamentosAsync(
        FabricaSemBanco fabrica, string email, string senha)
    {
        var contas = new AuxiliarDeContas(fabrica, "", "");
        using var cliente = contas.ClienteCom(await contas.EntrarAsync(email, senha));
        var resposta = await cliente.GetAsync("/me/treinamentos", TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.OK, resposta.StatusCode);
        return await Json.LerAsync<List<TreinamentoResposta>>(resposta);
    }

    [Fact]
    public async Task Os_treinamentos_de_exemplo_tem_as_tres_situacoes_e_a_Ana_ve_os_tres_dela_no_login()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using var fabrica = Fabrica(connectionString, senha: senha);
        using var cliente = fabrica.CreateClient();

        Assert.Equal(9, await ContarAsync(connectionString, TotalDeTreinamentos));

        var daAna = await MeusTreinamentosAsync(fabrica, EmailDaAna, senha);
        Assert.Equal(3, daAna.Count);
        var valido = Assert.Single(daAna, t => t.TipoNome == "Impressora 3D FDM");
        var vencido = Assert.Single(daAna, t => t.TipoNome == "Cortadora a laser");
        var revogado = Assert.Single(daAna, t => t.TipoNome == "Impressora 3D de resina");
        Assert.Equal(SituacaoDoTreinamento.Valido, valido.Situacao);
        Assert.Equal(SituacaoDoTreinamento.Vencido, vencido.Situacao);
        Assert.Equal(SituacaoDoTreinamento.Revogado, revogado.Situacao);
        Assert.Equal("Descarte de resina fora do recipiente.", revogado.MotivoDaRevogacao);
        Assert.Equal("Beto Bolsista", revogado.RevogadoPorNome);
        Assert.Equal("Beto Bolsista", valido.RegistradoPorNome);

        var doBeto = await MeusTreinamentosAsync(fabrica, EmailDoBeto, senha);
        Assert.Equal(5, doBeto.Count);
        Assert.Equal(4, doBeto.Count(t => t.Situacao == SituacaoDoTreinamento.Valido));
        var antigo = Assert.Single(doBeto, t => t.Situacao == SituacaoDoTreinamento.Vencido);
        Assert.Equal("Impressora 3D FDM", antigo.TipoNome);
        Assert.Equal("Carla Coordenadora", antigo.RegistradoPorNome);

        var daCarla = await MeusTreinamentosAsync(fabrica, EmailDaCarla, senha);
        var dela = Assert.Single(daCarla);
        Assert.Equal(SituacaoDoTreinamento.Valido, dela.Situacao);
        Assert.Equal("Cortadora a laser", dela.TipoNome);
    }

    [Fact]
    public async Task Subir_de_novo_nao_duplica_os_treinamentos()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using (var primeira = Fabrica(connectionString, senha: senha))
        {
            using var cliente = primeira.CreateClient();
        }

        await using var segunda = Fabrica(connectionString, senha: senha);
        using var outroCliente = segunda.CreateClient();

        Assert.Equal(9, await ContarAsync(connectionString, TotalDeTreinamentos));
    }

    [Fact]
    public async Task Sem_a_senha_nenhum_treinamento_entra_porque_nao_ha_pessoas()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = Fabrica(connectionString, senha: null);

        using var cliente = fabrica.CreateClient();

        Assert.Equal(0, await ContarAsync(connectionString, TotalDeTreinamentos));
    }

    [Fact]
    public async Task Tipo_renomeado_fica_de_fora_sem_erro_e_so_os_que_existem_entram()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using (var primeira = Fabrica(connectionString, aplicar: true, senha: null))
        {
            using var cliente = primeira.CreateClient();
        }

        await ExecutarAsync(connectionString, "UPDATE tipos_de_equipamento SET nome = 'Laser renomeado' WHERE nome = 'Cortadora a laser'");
        await using var segunda = Fabrica(connectionString, senha: senha);
        using var outroCliente = segunda.CreateClient();

        // Os 3 treinamentos da cortadora (Ana, Beto e Carla) saem; ficam 6.
        Assert.Equal(6, await ContarAsync(connectionString, TotalDeTreinamentos));
    }

    private const string TotalDeReservas = "SELECT count(*) FROM reservas";

    private static async Task<List<ReservaResposta>> MinhasReservasAsync(FabricaSemBanco fabrica, string email, string senha)
    {
        var contas = new AuxiliarDeContas(fabrica, "", "");
        using var cliente = contas.ClienteCom(await contas.EntrarAsync(email, senha));
        var resposta = await cliente.GetAsync("/me/reservas", TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.OK, resposta.StatusCode);
        return await Json.LerAsync<List<ReservaResposta>>(resposta);
    }

    private static readonly TimeSpan Brasilia = TimeSpan.FromHours(-3);

    /// <summary>Quantos dias, no calendário de Brasília, o instante está depois de hoje (negativo: antes).</summary>
    private static int DiasDeHoje(DateTimeOffset instante) =>
        (instante.ToOffset(Brasilia).Date - TimeProvider.System.GetUtcNow().ToOffset(Brasilia).Date).Days;

    [Fact]
    public async Task As_reservas_de_exemplo_tem_ativas_passada_e_canceladas_e_a_Ana_ve_as_4_dela_no_login()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using var fabrica = Fabrica(connectionString, senha: senha);
        using var cliente = fabrica.CreateClient();

        Assert.Equal(9, await ContarAsync(connectionString, TotalDeReservas));
        Assert.Equal(7, await ContarAsync(connectionString, "SELECT count(*) FROM reservas WHERE situacao = 'Ativa'"));
        Assert.Equal(1, await ContarAsync(connectionString, "SELECT count(*) FROM reservas WHERE situacao = 'CanceladaPelaEquipe'"));
        Assert.Equal(1, await ContarAsync(connectionString, "SELECT count(*) FROM reservas WHERE situacao = 'CanceladaPeloDono'"));

        var daAna = await MinhasReservasAsync(fabrica, EmailDaAna, senha);
        Assert.Equal(4, daAna.Count);
        // Do início mais recente para o mais antigo: depois de amanhã, amanhã, ontem e há 5 dias.
        Assert.Equal(
            ["Impressora FDM 2", "Impressora FDM 1", "Impressora FDM 3", "Impressora de resina"],
            daAna.Select(r => r.EquipamentoNome));
        Assert.All(daAna, r => Assert.Equal(FinalidadeDaReserva.ProjetoPessoal, r.Finalidade));

        var daFdm2 = daAna[0];
        Assert.Equal(SituacaoDaReserva.CanceladaPeloDono, daFdm2.Situacao);
        Assert.Equal("Ana Aluna", daFdm2.CanceladaPorNome);
        Assert.Equal(2, DiasDeHoje(daFdm2.Inicio));
        Assert.Equal(TimeSpan.FromHours(4), daFdm2.Fim - daFdm2.Inicio);

        var daFdm1 = daAna[1];
        Assert.Equal(SituacaoDaReserva.Ativa, daFdm1.Situacao);
        Assert.Equal("Suporte de celular", daFdm1.Descricao);
        Assert.Equal(1, DiasDeHoje(daFdm1.Inicio));
        Assert.Equal(9, daFdm1.Inicio.ToOffset(Brasilia).Hour);
        Assert.Equal(13, daFdm1.Fim.ToOffset(Brasilia).Hour);

        var passada = daAna[2];
        Assert.Equal(SituacaoDaReserva.Ativa, passada.Situacao);
        Assert.Equal(-1, DiasDeHoje(passada.Inicio));
        Assert.Equal(14, passada.Inicio.ToOffset(Brasilia).Hour);
        Assert.True(passada.Fim < TimeProvider.System.GetUtcNow());

        var revogada = daAna[3];
        Assert.Equal(SituacaoDaReserva.CanceladaPelaEquipe, revogada.Situacao);
        Assert.Equal("Treinamento revogado", revogada.MotivoDoCancelamento);
        Assert.Equal("Beto Bolsista", revogada.CanceladaPorNome);
        Assert.Equal(-5, DiasDeHoje(revogada.Inicio));
        // Cancelada há 7 dias, a mesma data da revogação do treinamento de exemplo.
        Assert.InRange(
            TimeProvider.System.GetUtcNow() - revogada.CanceladaEm!.Value,
            TimeSpan.FromDays(7) - TimeSpan.FromHours(1),
            TimeSpan.FromDays(7) + TimeSpan.FromHours(1));

        // Sem a da estação de solda (1.12), que tem o próprio teste: o dia dela depende do dia da semana de hoje.
        var doBeto = (await MinhasReservasAsync(fabrica, EmailDoBeto, senha))
            .Where(r => r.EquipamentoNome != "Estação de solda 1")
            .ToList();
        Assert.Equal(3, doBeto.Count);
        var resina = doBeto[0];
        var laser = doBeto[1];
        Assert.Equal("Impressora de resina", resina.EquipamentoNome);
        Assert.Equal(FinalidadeDaReserva.DemandaDoParque, resina.Finalidade);
        Assert.Equal(TimeSpan.FromHours(8), resina.Fim - resina.Inicio);
        Assert.Equal(3, DiasDeHoje(resina.Inicio));
        Assert.Equal("Cortadora a laser", laser.EquipamentoNome);
        Assert.Equal(FinalidadeDaReserva.DemandaDoParque, laser.Finalidade);
        Assert.Equal("Prof. Daniel (TCC de Engenharia)", laser.Solicitante);
        Assert.Equal(TimeSpan.FromHours(4), laser.Fim - laser.Inicio);

        var daCarla = Assert.Single(await MinhasReservasAsync(fabrica, EmailDaCarla, senha));
        Assert.Equal("Cortadora a laser", daCarla.EquipamentoNome);
        Assert.Equal(FinalidadeDaReserva.ProjetoPessoal, daCarla.Finalidade);
        Assert.Equal(TimeSpan.FromHours(1), daCarla.Fim - daCarla.Inicio);
        Assert.Equal(2, DiasDeHoje(daCarla.Inicio));
    }

    [Fact]
    public async Task O_Beto_tem_uma_reserva_de_hoje_das_8h_as_20h_na_FDM_2_criada_ontem()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using var fabrica = Fabrica(connectionString, senha: senha);
        using var cliente = fabrica.CreateClient();

        var doBeto = await MinhasReservasAsync(fabrica, EmailDoBeto, senha);

        var hoje = Assert.Single(doBeto, r => DiasDeHoje(r.Inicio) == 0);
        Assert.Equal("Impressora FDM 2", hoje.EquipamentoNome);
        Assert.Equal(FinalidadeDaReserva.DemandaDoParque, hoje.Finalidade);
        Assert.Equal(SituacaoDaReserva.Ativa, hoje.Situacao);
        Assert.Equal(8, hoje.Inicio.ToOffset(Brasilia).Hour);
        Assert.Equal(20, hoje.Fim.ToOffset(Brasilia).Hour);
        Assert.InRange(
            TimeProvider.System.GetUtcNow() - hoje.CriadaEm,
            TimeSpan.FromDays(1) - TimeSpan.FromHours(1),
            TimeSpan.FromDays(1) + TimeSpan.FromHours(1));
    }

    [Fact]
    public async Task Subir_de_novo_nao_duplica_as_reservas_e_sem_a_senha_nenhuma_reserva_entra()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using (var primeira = Fabrica(connectionString, senha: senha))
        {
            using var cliente = primeira.CreateClient();
        }

        await using (var segunda = Fabrica(connectionString, senha: senha))
        {
            using var outroCliente = segunda.CreateClient();
        }

        Assert.Equal(9, await ContarAsync(connectionString, TotalDeReservas));

        var semSenha = await bancos.NovoBancoAsync();
        await using var fabricaSemSenha = Fabrica(semSenha, senha: null);
        using var terceiroCliente = fabricaSemSenha.CreateClient();
        Assert.Equal(0, await ContarAsync(semSenha, TotalDeReservas));
    }

    [Fact]
    public async Task Tipo_renomeado_deixa_de_fora_so_as_reservas_que_dependem_do_treinamento_dele_sem_erro()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using (var primeira = Fabrica(connectionString, aplicar: true, senha: null))
        {
            using var cliente = primeira.CreateClient();
        }

        await ExecutarAsync(connectionString, "UPDATE tipos_de_equipamento SET nome = 'Laser renomeado' WHERE nome = 'Cortadora a laser'");
        await using var segunda = Fabrica(connectionString, senha: AuxiliarDeContas.NovaSenha());
        using var outroCliente = segunda.CreateClient();

        // Sem os treinamentos de laser, saem a demanda do Beto e a pessoal da Carla; ficam as 7 outras (a da estação de solda não pede treinamento).
        Assert.Equal(7, await ContarAsync(connectionString, TotalDeReservas));
    }

    // ---- O recurso novo do 1.12: a cortadora só da Equipe e as estações de solda (plano do 1.12, decisão 11) ----

    private static async Task<List<string>> LerLinhasAsync(string connectionString, string consulta)
    {
        await using var fonte = NpgsqlDataSource.Create(connectionString);
        await using var cmd = fonte.CreateCommand(consulta);
        await using var leitor = await cmd.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var linhas = new List<string>();
        while (await leitor.ReadAsync(TestContext.Current.CancellationToken))
        {
            linhas.Add(leitor.GetString(0));
        }

        return linhas;
    }

    [Fact]
    public async Task A_cortadora_e_so_da_Equipe_e_as_estacoes_de_solda_nao_exigem_treinamento_e_tem_janela_de_segunda_a_sexta()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = Fabrica(connectionString, senha: AuxiliarDeContas.NovaSenha());
        using var cliente = fabrica.CreateClient();

        Assert.Equal(
            [
                "Cortadora a laser|Equipe|sem janela",
                "Estação de solda 1|Usuario|{1,2,3,4,5} 08:00:00-18:00:00",
                "Estação de solda 2|Usuario|{1,2,3,4,5} 08:00:00-18:00:00",
                "Impressora FDM 1|Usuario|sem janela",
                "Impressora FDM 2|Usuario|sem janela",
                "Impressora FDM 3|Usuario|sem janela",
                "Impressora de resina|Usuario|sem janela",
                "Scanner 3D|Usuario|sem janela",
            ],
            await LerLinhasAsync(
                connectionString,
                """
                SELECT nome || '|' || papel_minimo || '|' ||
                    CASE WHEN dias_disponiveis IS NULL THEN 'sem janela'
                         ELSE dias_disponiveis::text || ' ' || abre_as::text || '-' || fecha_as::text END
                FROM equipamentos ORDER BY nome COLLATE "C"
                """));
        Assert.Equal(
            ["Estação de solda|false|240"],
            await LerLinhasAsync(
                connectionString,
                """
                SELECT nome || '|' || exige_treinamento::text || '|' || (extract(epoch FROM duracao_maxima_pessoal) / 60)::int::text
                FROM tipos_de_equipamento WHERE NOT exige_treinamento
                """));
        Assert.Equal(
            4,
            await ContarAsync(connectionString, "SELECT count(*) FROM tipos_de_equipamento WHERE exige_treinamento"));
    }

    [Fact]
    public async Task A_reserva_do_Beto_na_estacao_de_solda_1_cai_no_proximo_dia_util_a_partir_de_amanha_das_14h_as_16h()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using var fabrica = Fabrica(connectionString, senha: senha);
        using var cliente = fabrica.CreateClient();

        var reserva = Assert.Single(
            await MinhasReservasAsync(fabrica, EmailDoBeto, senha), r => r.EquipamentoNome == "Estação de solda 1");

        Assert.Equal(FinalidadeDaReserva.ProjetoPessoal, reserva.Finalidade);
        Assert.Equal(SituacaoDaReserva.Ativa, reserva.Situacao);
        var hoje = TimeProvider.System.GetUtcNow().ToOffset(Brasilia).Date;
        var diasAteLa = DiasDeHoje(reserva.Inicio);
        var dia = hoje.AddDays(diasAteLa).DayOfWeek;
        Assert.InRange(diasAteLa, 1, 3);
        Assert.NotEqual(DayOfWeek.Saturday, dia);
        Assert.NotEqual(DayOfWeek.Sunday, dia);
        // O primeiro dia útil a partir de amanhã: os dias entre amanhã e ele são de fim de semana.
        Assert.All(
            Enumerable.Range(1, diasAteLa - 1),
            d => Assert.True(hoje.AddDays(d).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday));
        Assert.Equal(14, reserva.Inicio.ToOffset(Brasilia).Hour);
        Assert.Equal(16, reserva.Fim.ToOffset(Brasilia).Hour);
    }

    [Fact]
    public async Task Todas_as_reservas_de_exemplo_que_ja_existiam_continuam_sendo_criadas_ao_lado_da_nova()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var fabrica = Fabrica(connectionString, senha: AuxiliarDeContas.NovaSenha());
        using var cliente = fabrica.CreateClient();

        var reservas = await LerLinhasAsync(
            connectionString,
            """
            SELECT linha FROM (
                SELECT u.nome || '|' || e.nome || '|' || r.finalidade || '|' || r.situacao AS linha
                FROM reservas r
                JOIN usuarios u ON u.id = r.operador_id
                JOIN equipamentos e ON e.id = r.equipamento_id
            ) t
            ORDER BY linha COLLATE "C"
            """);

        Assert.Equal(
            [
                "Ana Aluna|Impressora FDM 1|ProjetoPessoal|Ativa",
                "Ana Aluna|Impressora FDM 2|ProjetoPessoal|CanceladaPeloDono",
                "Ana Aluna|Impressora FDM 3|ProjetoPessoal|Ativa",
                "Ana Aluna|Impressora de resina|ProjetoPessoal|CanceladaPelaEquipe",
                "Beto Bolsista|Cortadora a laser|DemandaDoParque|Ativa",
                "Beto Bolsista|Estação de solda 1|ProjetoPessoal|Ativa",
                "Beto Bolsista|Impressora FDM 2|DemandaDoParque|Ativa",
                "Beto Bolsista|Impressora de resina|DemandaDoParque|Ativa",
                "Carla Coordenadora|Cortadora a laser|ProjetoPessoal|Ativa",
            ],
            reservas);
    }

    [Fact]
    public async Task A_Ana_reserva_uma_estacao_de_solda_sem_treinamento_e_nao_reserva_a_cortadora()
    {
        var connectionString = await bancos.NovoBancoAsync();
        var senha = AuxiliarDeContas.NovaSenha();
        await using var fabrica = Fabrica(connectionString, senha: senha);
        var contas = new AuxiliarDeContas(fabrica, "", "");
        using var daAna = contas.ClienteCom(await contas.EntrarAsync(EmailDaAna, senha));
        var ct = TestContext.Current.CancellationToken;
        var maquinas = await Json.LerAsync<List<ReservaMakerspace.Contratos.Equipamentos.EquipamentoResposta>>(
            await daAna.GetAsync("/equipamentos", ct));
        var solda2 = Assert.Single(maquinas, m => m.Nome == "Estação de solda 2");
        var cortadora = Assert.Single(maquinas, m => m.Nome == "Cortadora a laser");
        // O primeiro dia útil a partir de amanhã, 9h–10h em Brasília.
        var dia = TimeProvider.System.GetUtcNow().ToOffset(Brasilia).Date.AddDays(1);
        while (dia.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            dia = dia.AddDays(1);
        }

        var inicio = new DateTimeOffset(dia.AddHours(9), Brasilia);

        var daSolda = await AuxiliarDeReservas.ReservarAsync(daAna, solda2.Id, inicio, inicio.AddHours(1));
        var daCortadora = await AuxiliarDeReservas.ReservarAsync(daAna, cortadora.Id, inicio, inicio.AddHours(1));

        Assert.Equal(System.Net.HttpStatusCode.Created, daSolda.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, daCortadora.StatusCode);
    }

    private static string PessoaComPapel(string email, string papel) =>
        $"SELECT count(*) FROM usuarios WHERE email = '{email}' AND papel = '{papel}'";
}
