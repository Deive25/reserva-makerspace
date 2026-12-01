using Microsoft.EntityFrameworkCore;
using ReservaMakerspace.Api.Dados;

namespace ReservaMakerspace.Api.Demonstracao;

/// <summary>
/// Apaga os dados de todas as tabelas do esquema <c>public</c> na subida, no modo demonstração (plano do 1.11,
/// decisão 3). A API dorme depois de 15 min sem uso e quem a acorda é uma visita nova: cada visita começa com o
/// parque arrumado. <b>Apaga tudo</b>: só roda com <c>Demo:Ativa</c>, e nunca no Compose nem no desenvolvimento.
/// </summary>
public static class RedefinicaoDoBanco
{
    // O histórico das migrações fica: sem ele, a próxima subida tentaria refazer o esquema inteiro.
    private const string HistoricoDeMigracoes = "__EFMigrationsHistory";

    public static async Task AplicarAsync(MakerspaceDbContext banco, ILogger logger)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync();

        // A lista vem do catálogo: uma tabela nova entra na limpeza sem mexer neste código.
        var tabelas = await banco.Database
            .SqlQuery<string>($"""
                SELECT table_name AS "Value" FROM information_schema.tables
                WHERE table_schema = 'public' AND table_type = 'BASE TABLE' AND table_name <> {HistoricoDeMigracoes}
                ORDER BY table_name
                """)
            .ToListAsync();

        if (tabelas.Count > 0)
        {
            // Os nomes vêm do catálogo do próprio banco, e não de quem faz o pedido; as aspas (duplicadas, se houver) os protegem.
            var lista = string.Join(", ", tabelas.Select(t => $"\"public\".\"{t.Replace("\"", "\"\"")}\""));
#pragma warning disable EF1002 // os nomes são do catálogo, não de entrada externa
            await banco.Database.ExecuteSqlRawAsync($"TRUNCATE TABLE {lista} RESTART IDENTITY CASCADE");
#pragma warning restore EF1002
        }

        await transacao.CommitAsync();
        logger.LogWarning("Modo demonstração: {Total} tabelas redefinidas (os dados anteriores foram apagados).", tabelas.Count);
    }
}
