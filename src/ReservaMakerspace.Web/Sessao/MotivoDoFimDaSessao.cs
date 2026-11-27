namespace ReservaMakerspace.Web.Sessao;

/// <summary>Por que a última sessão acabou: decide se o login mostra o aviso "Sua sessão expirou".</summary>
public enum MotivoDoFimDaSessao
{
    /// <summary>A pessoa clicou em "Sair".</summary>
    Saiu,

    /// <summary><c>expiraEm</c> vencido ou um 401 da API.</summary>
    Expirou,
}
