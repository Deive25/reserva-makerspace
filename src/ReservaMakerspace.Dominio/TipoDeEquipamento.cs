namespace ReservaMakerspace.Dominio;

/// <summary>
/// Categoria de máquina (impressora 3D, cortadora a laser...). O treinamento vale para o tipo,
/// e a duração máxima de uma reserva pessoal também (spec §4.1).
/// </summary>
public class TipoDeEquipamento
{
    public Guid Id { get; set; }

    public string Nome { get; set; } = "";

    public TimeSpan DuracaoMaximaPessoal { get; set; }

    /// <summary>
    /// Se falso, a regra 3 da §4.2 (treinamento válido) não vale para as máquinas do tipo: é o "item" do plano do 1.12
    /// (decisão 1), como uma estação de solda. Verdadeiro por padrão.
    /// </summary>
    public bool ExigeTreinamento { get; set; } = true;
}
