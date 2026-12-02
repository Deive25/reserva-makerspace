using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Api.Dados;

/// <summary>
/// Dados de exemplo do Itec Park, aplicados na subida quando <c>DadosDeExemplo:Aplicar</c> é verdadeiro
/// (ADR 0004). Só <b>cria</b>: nunca altera nem apaga. Os treinamentos e as reservas de exemplo entram só se ainda não houver nenhum(a).
/// </summary>
public static class DadosDeExemplo
{
    // O papel mínimo e a janela valem para todas as máquinas do tipo de exemplo (plano do 1.12, decisão 11).
    private sealed record TipoDeExemplo(
        string Nome,
        int Minutos,
        string[] Maquinas,
        string[]? Inativas = null,
        bool ExigeTreinamento = true,
        Papel PapelMinimo = Papel.Usuario,
        JanelaDeDisponibilidade? Janela = null);

    private sealed record PessoaDeExemplo(string Nome, string Email, Papel Papel);

    private static readonly TipoDeExemplo[] Tipos =
    [
        // Só a Equipe reserva a cortadora: o aluno pede ao bolsista, como na história do parque (1.12, decisão 11).
        new("Cortadora a laser", 120, ["Cortadora a laser"], PapelMinimo: Papel.Equipe),
        new("Impressora 3D FDM", 720, ["Impressora FDM 1", "Impressora FDM 2", "Impressora FDM 3"]),
        new("Impressora 3D de resina", 480, ["Impressora de resina"]),
        // A máquina inativa existe para mostrar, na tela e nos testes, o caso da máquina fora de uso.
        new("Scanner 3D", 120, [], Inativas: ["Scanner 3D"]),
        // Um "item": sem treinamento, e só em dia útil, das 8h às 18h (a janela mostra a regra nas telas).
        new(
            "Estação de solda",
            240,
            ["Estação de solda 1", "Estação de solda 2"],
            ExigeTreinamento: false,
            Janela: new JanelaDeDisponibilidade(
                [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
                new TimeOnly(8, 0),
                new TimeOnly(18, 0))),
    ];

    // O domínio .example é reservado: nenhum e-mail enviado a ele chega a alguém.
    private const string EmailDaAna = "aluna@makerspace.example";
    private const string EmailDoBeto = "bolsista@makerspace.example";
    private const string EmailDaCarla = "coordenadora@makerspace.example";

    private static readonly PessoaDeExemplo[] Pessoas =
    [
        new("Ana Aluna", EmailDaAna, Papel.Usuario),
        new("Beto Bolsista", EmailDoBeto, Papel.Equipe),
        new("Carla Coordenadora", EmailDaCarla, Papel.Coordenacao),
    ];

    /// <summary>O e-mail da conta de exemplo de cada papel: as que o <c>POST /auth/demo</c> usa.</summary>
    public static string EmailDaContaDe(Papel papel) => Pessoas.Single(p => p.Papel == papel).Email;

    /// <summary>Se o e-mail é de uma das três contas de exemplo (a trava do papel no modo demonstração).</summary>
    public static bool EhContaDeExemplo(string? email) =>
        Pessoas.Any(p => string.Equals(p.Email, email, StringComparison.OrdinalIgnoreCase));

    /// <param name="semSenha">
    /// Modo demonstração: as três pessoas são criadas sem senha, e só se entra nelas pelo <c>POST /auth/demo</c>.
    /// Assim a produção não guarda a <c>DadosDeExemplo:Senha</c> e a subida poupa três <i>hashes</i> de senha.
    /// </param>
    public static async Task AplicarAsync(
        MakerspaceDbContext banco,
        UserManager<Usuario> usuarios,
        IConfiguration configuracao,
        TimeProvider relogio,
        ILogger logger,
        bool semSenha = false)
    {
        await CriarTiposEMaquinasAsync(banco, logger);
        await CriarPessoasAsync(usuarios, configuracao["DadosDeExemplo:Senha"], semSenha, logger);
        await CriarTreinamentosAsync(banco, relogio, logger);
        await CriarReservasAsync(banco, relogio, logger);
    }

    // Só se não houver nenhum tipo: uma máquina renomeada pela Coordenação não volta com o nome antigo.
    private static async Task CriarTiposEMaquinasAsync(MakerspaceDbContext banco, ILogger logger)
    {
        if (await banco.TiposDeEquipamento.AnyAsync())
        {
            return;
        }

        foreach (var exemplo in Tipos)
        {
            var tipo = new TipoDeEquipamento
            {
                Nome = exemplo.Nome,
                DuracaoMaximaPessoal = TimeSpan.FromMinutes(exemplo.Minutos),
                ExigeTreinamento = exemplo.ExigeTreinamento,
            };
            banco.TiposDeEquipamento.Add(tipo);
            foreach (var nome in exemplo.Maquinas)
            {
                banco.Equipamentos.Add(new Equipamento
                {
                    Nome = nome,
                    Tipo = tipo,
                    Ativo = true,
                    PapelMinimo = exemplo.PapelMinimo,
                    // Uma cópia por máquina: o EF Core não deixa duas entidades dividirem o mesmo objeto de tipo complexo.
                    Janela = exemplo.Janela is { } j ? new JanelaDeDisponibilidade(j.Dias, j.AbreAs, j.FechaAs) : null,
                });
            }

            foreach (var nome in exemplo.Inativas ?? [])
            {
                banco.Equipamentos.Add(new Equipamento { Nome = nome, Tipo = tipo, Ativo = false });
            }
        }

        await banco.SaveChangesAsync();
        logger.LogInformation("Tipos de equipamento e máquinas de exemplo criados.");
    }

    // Datas relativas ao "agora" da subida que os cria (plano do 1.4, decisão 12).
    private sealed record TreinamentoDeExemplo(
        string Pessoa,
        string Tipo,
        int MesesAtras,
        string RegistradoPor,
        int? RevogadoHaDias = null,
        string? Motivo = null);

    private const string TipoFdm = "Impressora 3D FDM";
    private const string TipoLaser = "Cortadora a laser";
    private const string TipoResina = "Impressora 3D de resina";
    private const string TipoScanner = "Scanner 3D";

    private static readonly TreinamentoDeExemplo[] Treinamentos =
    [
        new(EmailDaAna, TipoFdm, 2, EmailDoBeto),
        // Vencido: mostra a renovação pendente.
        new(EmailDaAna, TipoLaser, 13, EmailDoBeto),
        new(EmailDaAna, TipoResina, 3, EmailDoBeto, RevogadoHaDias: 7, Motivo: "Descarte de resina fora do recipiente."),
        new(EmailDoBeto, TipoLaser, 6, EmailDaCarla),
        new(EmailDoBeto, TipoFdm, 6, EmailDaCarla),
        new(EmailDoBeto, TipoResina, 6, EmailDaCarla),
        new(EmailDoBeto, TipoScanner, 6, EmailDaCarla),
        // Registro anterior à renovação: mostra o histórico.
        new(EmailDoBeto, TipoFdm, 18, EmailDaCarla),
        new(EmailDaCarla, TipoLaser, 1, EmailDoBeto),
    ];

    // Só se ainda não houver nenhum treinamento, e só para quem existe: uma pessoa sem conta ou um tipo
    // renomeado pela Coordenação fica de fora, sem erro.
    private static async Task CriarTreinamentosAsync(MakerspaceDbContext banco, TimeProvider relogio, ILogger logger)
    {
        if (await banco.Treinamentos.AnyAsync())
        {
            return;
        }

        var pessoas = await banco.Users.AsNoTracking()
            .Where(u => u.Email != null)
            .ToDictionaryAsync(u => u.Email!, u => u.Id);
        var tipos = await banco.TiposDeEquipamento.AsNoTracking().ToDictionaryAsync(t => t.Nome, t => t.Id);
        var agora = relogio.GetUtcNow();

        var criados = 0;
        foreach (var exemplo in Treinamentos)
        {
            if (!pessoas.TryGetValue(exemplo.Pessoa, out var pessoaId)
                || !pessoas.TryGetValue(exemplo.RegistradoPor, out var registradoPorId)
                || !tipos.TryGetValue(exemplo.Tipo, out var tipoId))
            {
                continue;
            }

            var treinamento = Treinamento.Registrar(pessoaId, tipoId, registradoPorId, agora.AddMonths(-exemplo.MesesAtras));
            if (exemplo.RevogadoHaDias is { } dias)
            {
                treinamento.Revogar(registradoPorId, exemplo.Motivo!, agora.AddDays(-dias));
            }

            banco.Treinamentos.Add(treinamento);
            criados++;
        }

        await banco.SaveChangesAsync();
        logger.LogInformation("Treinamentos de exemplo criados: {Total}.", criados);
    }

    // Os horários são horas cheias de Brasília (UTC−3, sem horário de verão desde 2019), contadas a partir do dia da
    // subida. A reserva passa pelo Reserva.Criar com o "agora" de quando teria sido feita (CriadaHaDias), como os
    // treinamentos acima (plano do 1.5, decisão 13).
    private sealed record CancelamentoDeExemplo(SituacaoDaReserva Situacao, string Autor, string? Motivo, int HaDias);

    private sealed record ReservaDeExemplo(
        string Pessoa,
        string Maquina,
        int DiasDeHoje,
        int HoraInicio,
        int HoraFim,
        FinalidadeDaReserva Finalidade,
        int CriadaHaDias,
        string? Solicitante = null,
        string? Descricao = null,
        CancelamentoDeExemplo? Cancelamento = null,
        bool ProximoDiaUtil = false);

    private static readonly TimeSpan Brasilia = TimeSpan.FromHours(-3);

    private static readonly ReservaDeExemplo[] Reservas =
    [
        new(EmailDaAna, "Impressora FDM 1", 1, 9, 13, FinalidadeDaReserva.ProjetoPessoal, 0, Descricao: "Suporte de celular"),
        // Já passou: o histórico.
        new(EmailDaAna, "Impressora FDM 3", -1, 14, 18, FinalidadeDaReserva.ProjetoPessoal, 2),
        // Cancelada pela revogação do treinamento de resina da Ana (a de exemplo do 1.4, há 7 dias).
        new(EmailDaAna, "Impressora de resina", -5, 10, 12, FinalidadeDaReserva.ProjetoPessoal, 8,
            Cancelamento: new(SituacaoDaReserva.CanceladaPelaEquipe, EmailDoBeto, "Treinamento revogado", 7)),
        new(EmailDaAna, "Impressora FDM 2", 2, 10, 14, FinalidadeDaReserva.ProjetoPessoal, 0,
            Cancelamento: new(SituacaoDaReserva.CanceladaPeloDono, EmailDaAna, null, 0)),
        // 4 h na cortadora: acima das 2 h do projeto pessoal, que a demanda do parque não tem.
        new(EmailDoBeto, "Cortadora a laser", 1, 14, 18, FinalidadeDaReserva.DemandaDoParque, 0,
            Solicitante: "Prof. Daniel (TCC de Engenharia)"),
        new(EmailDoBeto, "Impressora de resina", 3, 8, 16, FinalidadeDaReserva.DemandaDoParque, 0),
        // Hoje, o dia todo: o quadro "Hoje no parque" do painel nunca fica vazio na visita à demonstração (1.11, decisão 17).
        // Criada ontem, porque as 8h de hoje já podem ter passado quando a API sobe.
        new(EmailDoBeto, "Impressora FDM 2", 0, 8, 20, FinalidadeDaReserva.DemandaDoParque, 1),
        new(EmailDaCarla, "Cortadora a laser", 2, 10, 11, FinalidadeDaReserva.ProjetoPessoal, 0),
        // Um item sem treinamento, dentro da janela da estação (seg–sex, 8h–18h): no próximo dia útil a partir de amanhã.
        // É do Beto, e não da Ana, para ela não chegar ao limite de 2 pessoais e o visitante da demonstração poder reservar.
        new(EmailDoBeto, "Estação de solda 1", 1, 14, 16, FinalidadeDaReserva.ProjetoPessoal, 0, ProximoDiaUtil: true),
    ];

    // Só se ainda não houver nenhuma reserva, e só para quem existe: uma pessoa sem conta, uma máquina renomeada ou um
    // treinamento que falta deixam a reserva de fora (a regra do domínio a recusa), sem erro.
    private static async Task CriarReservasAsync(MakerspaceDbContext banco, TimeProvider relogio, ILogger logger)
    {
        if (await banco.Reservas.AnyAsync())
        {
            return;
        }

        var pessoas = await banco.Users.AsNoTracking()
            .Where(u => u.Email != null)
            .ToDictionaryAsync(u => u.Email!);
        var maquinas = await banco.Equipamentos.AsNoTracking().Include(e => e.Tipo).ToDictionaryAsync(e => e.Nome);
        var treinamentos = await banco.Treinamentos.AsNoTracking().ToListAsync();
        var agora = relogio.GetUtcNow();
        var hoje = agora.ToOffset(Brasilia).Date;

        var criadas = new List<Reserva>();
        foreach (var exemplo in Reservas)
        {
            if (!pessoas.TryGetValue(exemplo.Pessoa, out var pessoa) || !maquinas.TryGetValue(exemplo.Maquina, out var maquina))
            {
                continue;
            }

            var diasDeHoje = exemplo.DiasDeHoje;
            while (exemplo.ProximoDiaUtil && hoje.AddDays(diasDeHoje).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                diasDeHoje++;
            }

            var inicio = new DateTimeOffset(hoje.AddDays(diasDeHoje).AddHours(exemplo.HoraInicio), Brasilia);
            var fim = new DateTimeOffset(hoje.AddDays(diasDeHoje).AddHours(exemplo.HoraFim), Brasilia);
            var criadaEm = agora.AddDays(-exemplo.CriadaHaDias);

            // O que a API leria do banco naquele momento: os treinamentos ainda não revogados e as pessoais ainda em pé.
            var treinadoAte = treinamentos
                .Where(t => t.UsuarioId == pessoa.Id && t.TipoId == maquina.TipoId
                    && t.RealizadoEm <= criadaEm && (t.RevogadoEm is null || t.RevogadoEm > criadaEm))
                .Max(t => (DateTimeOffset?)t.ValidoAte);
            var pessoaisAtivas = criadas.Count(r =>
                r.OperadorId == pessoa.Id
                && r.Finalidade == FinalidadeDaReserva.ProjetoPessoal
                && r.CriadaEm <= criadaEm
                && r.Fim > criadaEm
                && (r.CanceladaEm is null || r.CanceladaEm > criadaEm));

            Reserva reserva;
            try
            {
                reserva = Reserva.Criar(
                    maquina, pessoa.Id, pessoa.Papel, exemplo.Finalidade, inicio, fim,
                    exemplo.Solicitante, exemplo.Descricao, treinadoAte, pessoaisAtivas, criadaEm);
            }
            catch (ReservaRecusadaException erro)
            {
                logger.LogInformation("Reserva de exemplo de {Pessoa} em {Maquina} ficou de fora: {Motivo}", exemplo.Pessoa, exemplo.Maquina, erro.Message);
                continue;
            }

            if (exemplo.Cancelamento is { } cancelamento && pessoas.TryGetValue(cancelamento.Autor, out var autor))
            {
                reserva.Cancelar(cancelamento.Situacao, autor.Id, cancelamento.Motivo, agora.AddDays(-cancelamento.HaDias));
            }

            criadas.Add(reserva);
            banco.Reservas.Add(reserva);
        }

        await banco.SaveChangesAsync();
        logger.LogInformation("Reservas de exemplo criadas: {Total}.", criadas.Count);
    }

    // Cada pessoa pelo e-mail: um papel ou uma senha que mudaram depois continuam como estão.
    private static async Task CriarPessoasAsync(UserManager<Usuario> usuarios, string? senha, bool semSenha, ILogger logger)
    {
        if (!semSenha && string.IsNullOrEmpty(senha))
        {
            logger.LogWarning(
                "DadosDeExemplo__Senha não foi definida: os tipos e as máquinas de exemplo entram, mas as pessoas de exemplo não.");
            return;
        }

        foreach (var pessoa in Pessoas)
        {
            if (await usuarios.FindByEmailAsync(pessoa.Email) is not null)
            {
                continue;
            }

            var usuario = new Usuario
            {
                UserName = pessoa.Email,
                Email = pessoa.Email,
                Nome = pessoa.Nome,
                Papel = pessoa.Papel,
            };
            var resultado = semSenha
                ? await usuarios.CreateAsync(usuario)
                : await usuarios.CreateAsync(usuario, senha!);
            if (!resultado.Succeeded)
            {
                var motivos = string.Join(" ", resultado.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Não foi possível criar a pessoa de exemplo {pessoa.Email}: {motivos}");
            }
        }

        logger.LogInformation("Pessoas de exemplo conferidas.");
    }
}
