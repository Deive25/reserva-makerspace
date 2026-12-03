using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReservaMakerspace.Api.Autenticacao;
using ReservaMakerspace.Api.Dados;
using ReservaMakerspace.Api.Erros;
using ReservaMakerspace.Api.Json;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Api.Controllers;

/// <summary>
/// Máquinas reserváveis. Os GET valem para qualquer pessoa logada e devolvem também as inativas
/// (a agenda precisa mostrá-las); o POST e o PUT são da Coordenação. Não há DELETE (spec §4.6).
/// </summary>
[ApiController]
[Route("equipamentos")]
public class EquipamentosController(MakerspaceDbContext banco, TimeProvider relogio) : ControllerBase
{
    /// <summary>A janela da agenda, inclusive: exatamente 31 dias passa, 1 segundo a mais não (§5).</summary>
    private const int JanelaMaximaDaAgendaEmDias = 31;

    [HttpGet]
    [ProducesResponseType<List<EquipamentoResposta>>(StatusCodes.Status200OK)]
    public async Task<List<EquipamentoResposta>> Listar() =>
        (await banco.Equipamentos.AsNoTracking().Include(e => e.Tipo)
            .OrderBy(e => e.Tipo.Nome).ThenBy(e => e.Nome).ThenBy(e => e.Id)
            .ToListAsync())
        .Select(e => e.Resposta())
        .ToList();

    [HttpGet("{id:guid}")]
    [ProducesResponseType<EquipamentoResposta>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Buscar(Guid id)
    {
        var maquina = await banco.Equipamentos.AsNoTracking().Include(e => e.Tipo).FirstOrDefaultAsync(e => e.Id == id);
        return maquina is null ? NaoEncontrado() : Ok(maquina.Resposta());
    }

    /// <summary>
    /// As máquinas ativas do tipo sem reserva ativa que cruze <c>[inicio, fim)</c>, em ordem de nome (plano do 1.6,
    /// decisão 1). Sem limite de janela da agenda: a resposta tem no máximo as máquinas do tipo, qualquer que seja o intervalo.
    /// Fica de fora a máquina fora da janela de disponibilidade e a de papel mínimo acima do de quem pergunta (plano do 1.12, decisão 6).
    /// </summary>
    [HttpGet("/disponibilidade")]
    [ProducesResponseType<List<EquipamentoResposta>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Disponibilidade(
        [FromQuery, Required(ErrorMessage = "Informe o tipo.")] Guid? tipoId,
        [ModelBinder(typeof(HorarioComFusoBinder)), Required(ErrorMessage = "Informe o início.")] DateTimeOffset? inicio,
        [ModelBinder(typeof(HorarioComFusoBinder)), Required(ErrorMessage = "Informe o fim.")] DateTimeOffset? fim)
    {
        if (fim <= inicio)
        {
            ModelState.AddModelError("fim", "O fim precisa ser depois do início.");
        }

        // Um tipo inexistente na query é erro de validação (400), como no corpo do POST /equipamentos.
        if (!await banco.TiposDeEquipamento.AnyAsync(t => t.Id == tipoId!.Value))
        {
            ModelState.AddModelError("tipoId", "Tipo de equipamento não encontrado.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        return Ok(await banco.MaquinasLivresAsync(tipoId!.Value, inicio!.Value, fim!.Value, User.PapelDoUsuario()));
    }

    /// <summary>
    /// As reservas ativas e as manutenções ativas que cruzam <c>[de, ate)</c>, inclusive a que começou antes e a que acaba
    /// depois, em ordem de início. Uma máquina inativa também tem agenda. A janela é de até 31 dias (§5). O id e o nome do
    /// operador seguem a regra da decisão 3: a Equipe vê todos, o Usuário só os das reservas dele. A manutenção é igual para
    /// todo mundo: id, início, fim e motivo, sem o nome de quem registrou (plano do 1.7, decisão 10).
    /// </summary>
    [HttpGet("{id:guid}/agenda")]
    [ProducesResponseType<AgendaResposta>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Agenda(
        Guid id,
        [ModelBinder(typeof(HorarioComFusoBinder)), Required(ErrorMessage = "Informe o início da janela.")] DateTimeOffset? de,
        [ModelBinder(typeof(HorarioComFusoBinder)), Required(ErrorMessage = "Informe o fim da janela.")] DateTimeOffset? ate)
    {
        if (ate <= de)
        {
            ModelState.AddModelError("ate", "O fim da janela precisa ser depois do início.");
        }
        else if (ate - de > TimeSpan.FromDays(JanelaMaximaDaAgendaEmDias))
        {
            ModelState.AddModelError("ate", $"A janela da agenda é de até {JanelaMaximaDaAgendaEmDias} dias.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var maquina = await banco.Equipamentos.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new { e.Id, e.Nome })
            .FirstOrDefaultAsync();
        if (maquina is null)
        {
            return NaoEncontrado();
        }

        var linhas = await banco.ReservasAtivasQueCruzamAsync(id, de!.Value, ate!.Value);
        var manutencoes = await banco.ManutencoesAtivasQueCruzamAsync(id, de.Value, ate.Value);
        var eu = Guid.Parse(User.FindFirstValue("sub")!);
        var ehDaEquipe = User.IsInRole(nameof(Papel.Equipe)) || User.IsInRole(nameof(Papel.Coordenacao));
        return Ok(new AgendaResposta(
            maquina.Id,
            maquina.Nome,
            de.Value.ToUniversalTime(),
            ate.Value.ToUniversalTime(),
            linhas.Select(l => l.Visivel(eu, ehDaEquipe)).ToList(),
            manutencoes));
    }


    [HttpPost]
    [Authorize(Policy = Politicas.Coordenacao)]
    [ProducesResponseType<EquipamentoResposta>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Criar(PedidoDeEquipamento pedido)
    {
        var tipo = await BuscarTipoAsync(pedido.TipoId!.Value);
        if (tipo is null)
        {
            return TipoInexistente();
        }

        var maquina = new Equipamento
        {
            Nome = pedido.Nome.Trim(),
            TipoId = tipo.Id,
            Tipo = tipo,
            Ativo = pedido.Ativo!.Value,
            PapelMinimo = pedido.PapelMinimo!.Value,
            Janela = pedido.Janela.ParaOADominio(),
        };
        banco.Equipamentos.Add(maquina);

        if (await GravarAsync() is { } conflito)
        {
            return conflito;
        }

        return Created($"/equipamentos/{maquina.Id}", Resposta(maquina));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politicas.Coordenacao)]
    [ProducesResponseType<EquipamentoResposta>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Alterar(Guid id, PedidoDeEquipamento pedido)
    {
        // Trava a linha da máquina antes de conferir as reservas, do mesmo jeito que a criação da reserva (FOR NO KEY
        // UPDATE, até o commit). Assim o PUT não cruza com uma reserva sendo criada: ou ela já foi confirmada e é vista
        // abaixo, ou espera este PUT e depois recusa a máquina inativa (ADR 0006).
        await using var transacao = await banco.Database.BeginTransactionAsync();
        var achou = await banco.Database
            .SqlQuery<Guid>($"""SELECT id AS "Value" FROM equipamentos WHERE id = {id} FOR NO KEY UPDATE""")
            .ToListAsync();
        if (achou.Count == 0)
        {
            return NaoEncontrado();
        }

        var maquina = await banco.Equipamentos.Include(e => e.Tipo).FirstAsync(e => e.Id == id);
        var tipo = await BuscarTipoAsync(pedido.TipoId!.Value);
        if (tipo is null)
        {
            return TipoInexistente();
        }

        // Desativar ou trocar o tipo com reservas ativas e futuras é recusado (spec §4.6). Renomear e reativar,
        // não. Para tirar a máquina de uso na hora, registra-se uma manutenção (1.7).
        var desativando = maquina.Ativo && !pedido.Ativo!.Value;
        var trocandoDeTipo = maquina.TipoId != tipo.Id;
        if (desativando || trocandoDeTipo)
        {
            var agora = relogio.GetUtcNow();
            var linhas = await banco.LinhasAsync(r =>
                r.EquipamentoId == id && r.Situacao == SituacaoDaReserva.Ativa && r.Fim > agora);
            // Só a Coordenação chega aqui: vê o id e o nome de todas.
            var eu = Guid.Parse(User.FindFirstValue("sub")!);
            var reservas = linhas.Select(l => l.Visivel(eu, ehDaEquipe: true)).ToList();
            if (reservas.Count > 0)
            {
                var problema = ProblemDetailsFactory.CreateProblemDetails(
                    HttpContext,
                    StatusCodes.Status409Conflict,
                    title: TitulosDeErro.Para(StatusCodes.Status409Conflict),
                    detail: $"A máquina tem reservas ativas que ainda não acabaram. Cancele-as antes de {(desativando ? "desativá-la" : "trocar o tipo")}.");
                problema.Extensions["conflitos"] = reservas;
                return new ObjectResult(problema) { StatusCode = StatusCodes.Status409Conflict };
            }
        }

        maquina.Nome = pedido.Nome.Trim();
        maquina.Tipo = tipo;
        maquina.Ativo = pedido.Ativo!.Value;
        // Mudar o papel ou a janela não mexe nas reservas já feitas (plano do 1.12, decisão 7): a regra vale daqui em diante.
        maquina.PapelMinimo = pedido.PapelMinimo!.Value;
        maquina.Janela = pedido.Janela.ParaOADominio();

        if (await GravarAsync() is { } conflito)
        {
            return conflito;
        }

        await transacao.CommitAsync();
        return Ok(Resposta(maquina));
    }

    private Task<TipoDeEquipamento?> BuscarTipoAsync(Guid tipoId) =>
        banco.TiposDeEquipamento.FirstOrDefaultAsync(t => t.Id == tipoId);

    /// <summary>Um <c>tipoId</c> do corpo que não existe é erro de validação (400); o 404 fica para o id da URL.</summary>
    private ActionResult TipoInexistente()
    {
        ModelState.AddModelError("tipoId", "Tipo de equipamento não encontrado.");
        return ValidationProblem(ModelState);
    }

    /// <summary>Grava e traduz a violação do índice único do nome em 409. Devolve <c>null</c> se gravou.</summary>
    private async Task<IActionResult?> GravarAsync()
    {
        try
        {
            await banco.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException erro) when (ViolacaoDeUnicidade.Eh(erro, MakerspaceDbContext.IndiceDoNomeDaMaquina))
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: TitulosDeErro.Para(StatusCodes.Status409Conflict),
                detail: "Já existe uma máquina com este nome.");
        }
    }

    private ObjectResult NaoEncontrado() =>
        Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: TitulosDeErro.Para(StatusCodes.Status404NotFound),
            detail: "Máquina não encontrada.");

    private static EquipamentoResposta Resposta(Equipamento e) => e.Resposta();
}
