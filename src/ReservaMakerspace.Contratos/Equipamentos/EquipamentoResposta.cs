using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Contratos.Equipamentos;

/// <summary>
/// Traz o nome do tipo para a agenda não precisar buscar cada tipo. <paramref name="PapelMinimo"/> e <paramref name="Janela"/>
/// são as regras de quem e quando reserva (plano do 1.12); <c>null</c> na janela é "sempre disponível".
/// </summary>
public record EquipamentoResposta(
    Guid Id,
    string Nome,
    Guid TipoId,
    string TipoNome,
    bool Ativo,
    Papel PapelMinimo,
    JanelaResposta? Janela);
