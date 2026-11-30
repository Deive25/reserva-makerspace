namespace ReservaMakerspace.Web.Sessao;

/// <summary>
/// Onde a sessão fica guardada. Atrás de uma interface para os testes usarem uma versão em memória, sem navegador
/// (plano do 1.8, decisão 5).
/// </summary>
public interface IArmazenamentoDaSessao
{
    ValueTask<string?> LerAsync(string chave);

    ValueTask GravarAsync(string chave, string valor);

    ValueTask RemoverAsync(string chave);
}
