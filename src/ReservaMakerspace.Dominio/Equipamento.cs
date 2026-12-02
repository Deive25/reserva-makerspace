namespace ReservaMakerspace.Dominio;

/// <summary>Uma máquina reservável. Desativar não apaga: o histórico de reservas continua (spec §4.6).</summary>
public class Equipamento
{
    public Guid Id { get; set; }

    public string Nome { get; set; } = "";

    public Guid TipoId { get; set; }

    public TipoDeEquipamento Tipo { get; set; } = null!;

    public bool Ativo { get; set; } = true;

    /// <summary>
    /// O menor papel que reserva a máquina. Os papéis são cumulativos (§4.5), então basta um mínimo: Usuário (todos, o
    /// padrão), Equipe (Equipe e Coordenação) ou Coordenação. Vale para as duas finalidades (plano do 1.12, decisão 2).
    /// </summary>
    public Papel PapelMinimo { get; set; } = Papel.Usuario;

    /// <summary>Quando a máquina aceita reserva. Nula: 24 h, todos os dias, como antes do 1.12 (decisão 3).</summary>
    public JanelaDeDisponibilidade? Janela { get; set; }

    /// <summary>O papel alcança o <see cref="PapelMinimo"/>? A ordem do enum é a da hierarquia (Usuário &lt; Equipe &lt; Coordenação).</summary>
    public bool AceitaReservaDe(Papel papel) => papel >= PapelMinimo;

    /// <summary>
    /// A reserva <c>[inicio, fim)</c> cabe na janela? Sem janela, sempre. É a regra que a criação da reserva e a consulta
    /// de máquinas livres dividem, para ela ficar num lugar só.
    /// </summary>
    public bool AceitaOHorario(DateTimeOffset inicio, DateTimeOffset fim) => Janela is null || Janela.Comporta(inicio, fim);
}
