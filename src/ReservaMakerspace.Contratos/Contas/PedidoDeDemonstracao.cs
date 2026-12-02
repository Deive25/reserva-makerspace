using System.ComponentModel.DataAnnotations;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Contratos.Contas;

/// <summary>Corpo do POST /auth/demo: o papel da conta de demonstração em que entrar (Usuario, Equipe ou Coordenacao).</summary>
public class PedidoDeDemonstracao
{
    [Required(ErrorMessage = "Informe o papel.")]
    public Papel? Papel { get; set; }
}
