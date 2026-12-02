namespace ReservaMakerspace.Contratos.Equipamentos;

public record TipoDeEquipamentoResposta(Guid Id, string Nome, int DuracaoMaximaPessoalMinutos, bool ExigeTreinamento);
