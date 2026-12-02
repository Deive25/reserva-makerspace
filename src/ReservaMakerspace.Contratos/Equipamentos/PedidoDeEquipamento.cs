using System.ComponentModel.DataAnnotations;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Contratos.Equipamentos;

/// <summary>
/// Corpo do POST e do PUT de máquina. O PUT substitui o recurso inteiro, inclusive <see cref="Ativo"/>:
/// se ele fosse opcional, um PUT feito só para renomear reativaria sem querer uma máquina inativa. Pelo mesmo motivo
/// <see cref="PapelMinimo"/> é obrigatório e <see cref="Janela"/> sempre vai, com <c>null</c> para "sempre disponível".
/// </summary>
public class PedidoDeEquipamento
{
    [Required(ErrorMessage = "Informe o nome.")]
    [StringLength(100, ErrorMessage = "O nome pode ter até 100 caracteres.")]
    public string Nome { get; set; } = "";

    [Required(ErrorMessage = "Informe o tipo de equipamento.")]
    public Guid? TipoId { get; set; }

    [Required(ErrorMessage = "Informe se a máquina está ativa.")]
    public bool? Ativo { get; set; }

    /// <summary>O menor papel que reserva a máquina: Usuario (todos), Equipe (Equipe e Coordenação) ou Coordenacao.</summary>
    [Required(ErrorMessage = "Informe quem pode reservar.")]
    public Papel? PapelMinimo { get; set; }

    /// <summary>Quando a máquina aceita reserva. <c>null</c>: sempre, 24 h (a tela manda <c>"janela": null</c> explícito).</summary>
    public PedidoDeJanela? Janela { get; set; }
}
