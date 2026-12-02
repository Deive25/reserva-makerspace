using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using ReservaMakerspace.Api.Dados;

namespace ReservaMakerspace.Testes.Integracao;

/// <summary>
/// A migração <c>JanelaEPapelPorMaquina</c> (plano do 1.12, decisão 9) sobre um banco que já tinha dados: as linhas que
/// existem ficam com <c>exige_treinamento = true</c>, <c>papel_minimo = 'Usuario'</c> e sem janela, que é o comportamento de antes.
/// </summary>
public class MigracaoDaJanelaTests(BancosDeTeste bancos) : IClassFixture<BancosDeTeste>
{
    // A última migração antes da do 1.12.
    private const string MigracaoAnterior = "20261126185241_Manutencoes";

    private static MakerspaceDbContext NovoContexto(string connectionString) =>
        new(new DbContextOptionsBuilder<MakerspaceDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    private static async Task ExecutarAsync(string connectionString, string comando)
    {
        await using var fonte = NpgsqlDataSource.Create(connectionString);
        await using var cmd = fonte.CreateCommand(comando);
        await cmd.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task As_linhas_que_ja_existiam_ficam_com_os_padroes_que_preservam_o_comportamento_de_antes()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using (var antes = NovoContexto(connectionString))
        {
            await antes.GetService<IMigrator>().MigrateAsync(MigracaoAnterior, TestContext.Current.CancellationToken);
        }

        await ExecutarAsync(
            connectionString,
            """
            INSERT INTO tipos_de_equipamento (id, nome, duracao_maxima_pessoal)
            VALUES ('11111111-1111-1111-1111-111111111111', 'Tipo antigo', interval '120 minutes');
            INSERT INTO equipamentos (id, nome, tipo_id, ativo)
            VALUES ('22222222-2222-2222-2222-222222222222', 'Máquina antiga', '11111111-1111-1111-1111-111111111111', true);
            """);

        await using (var depois = NovoContexto(connectionString))
        {
            await depois.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(
            1,
            await BancosDeTeste.ContarAsync(
                connectionString, "SELECT count(*) FROM tipos_de_equipamento WHERE nome = 'Tipo antigo' AND exige_treinamento"));
        Assert.Equal(
            1,
            await BancosDeTeste.ContarAsync(
                connectionString,
                """
                SELECT count(*) FROM equipamentos
                WHERE nome = 'Máquina antiga' AND papel_minimo = 'Usuario'
                    AND dias_disponiveis IS NULL AND abre_as IS NULL AND fecha_as IS NULL
                """));
    }

    [Fact]
    public async Task O_modelo_do_EF_nao_tem_mudanca_pendente_depois_da_migracao()
    {
        var connectionString = await bancos.NovoBancoAsync();
        await using var banco = NovoContexto(connectionString);

        // O snapshot das migrações e o modelo do código dizem a mesma coisa: nada a gerar numa próxima migração.
        Assert.False(banco.Database.HasPendingModelChanges());
    }
}
