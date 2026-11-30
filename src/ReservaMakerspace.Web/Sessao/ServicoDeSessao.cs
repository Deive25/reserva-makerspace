using System.Text.Json;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Web.Comunicacao;

namespace ReservaMakerspace.Web.Sessao;

/// <summary>
/// A sessão de quem entrou: a <see cref="RespostaDeLogin"/> inteira (token, <c>expiraEm</c> e o usuário com o papel),
/// guardada no armazenamento da aba. Acaba em três casos: "Sair", <c>expiraEm</c> vencido ao ler (pelo
/// <see cref="TimeProvider"/>) e um 401 da API (plano do 1.8, decisão 5). Quem leva ao login é o
/// <c>RedirecionarParaLogin</c>, que lê o <see cref="Motivo"/> daqui.
/// </summary>
public sealed class ServicoDeSessao(IArmazenamentoDaSessao armazenamento, TimeProvider relogio)
{
    public const string Chave = "reserva-makerspace:sessao";

    private RespostaDeLogin? _atual;
    private bool _carregada;

    /// <summary>Por que a última sessão acabou (<c>null</c> enquanto nunca houve sessão ou há uma aberta). Fonte única do aviso do login.</summary>
    public MotivoDoFimDaSessao? Motivo { get; private set; }

    /// <summary>Avisa que alguém entrou ou saiu (o provedor de autenticação reage).</summary>
    public event Action? Mudou;

    /// <summary>A sessão válida, ou <c>null</c> (sem sessão, ilegível ou vencida: nos dois últimos casos ela é descartada).</summary>
    public async ValueTask<RespostaDeLogin?> ObterAsync()
    {
        if (!_carregada)
        {
            _atual = await LerDoArmazenamentoAsync();
            _carregada = true;
        }

        if (_atual is not null && _atual.ExpiraEm <= relogio.GetUtcNow())
        {
            await EncerrarAsync(MotivoDoFimDaSessao.Expirou);
        }

        return _atual;
    }

    public async Task EntrarAsync(RespostaDeLogin resposta)
    {
        _atual = resposta;
        _carregada = true;
        Motivo = null;
        await armazenamento.GravarAsync(Chave, JsonSerializer.Serialize(resposta, OpcoesDeJson.Padrao));
        Mudou?.Invoke();
    }

    /// <summary>
    /// Troca o usuário da sessão aberta (mantém o token e o <c>expiraEm</c>), grava e avisa. É o caso de quem muda o próprio
    /// papel: a API lê o papel do banco a cada pedido, e o menu e as páginas precisam acompanhar (plano do 1.9, decisão 8).
    /// Sem sessão aberta, não faz nada.
    /// </summary>
    public async Task AtualizarUsuarioAsync(UsuarioResposta usuario)
    {
        var sessao = await ObterAsync();
        if (sessao is null)
        {
            return;
        }

        _atual = sessao with { Usuario = usuario };
        await armazenamento.GravarAsync(Chave, JsonSerializer.Serialize(_atual, OpcoesDeJson.Padrao));
        Mudou?.Invoke();
    }

    /// <summary>"Sair": limpa a sessão e avisa. O login abre sem aviso.</summary>
    public Task SairAsync() => EncerrarAsync(MotivoDoFimDaSessao.Saiu);

    /// <summary>
    /// O 401 da API. Só vale se ainda há sessão: depois de "Sair" (ou de um vencimento já tratado), um 401 atrasado de outro
    /// pedido não troca o motivo nem avisa de novo.
    /// </summary>
    public Task ExpirarAsync() => _atual is null ? Task.CompletedTask : EncerrarAsync(MotivoDoFimDaSessao.Expirou);

    private async Task EncerrarAsync(MotivoDoFimDaSessao motivo)
    {
        _atual = null;
        _carregada = true;
        Motivo = motivo;
        await armazenamento.RemoverAsync(Chave);
        Mudou?.Invoke();
    }

    private async ValueTask<RespostaDeLogin?> LerDoArmazenamentoAsync()
    {
        var texto = await armazenamento.LerAsync(Chave);
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<RespostaDeLogin>(texto, OpcoesDeJson.Padrao);
        }
        catch (JsonException)
        {
            // Um valor que não é uma sessão (outra versão do app, lixo): descarta em vez de quebrar a tela.
            await armazenamento.RemoverAsync(Chave);
            return null;
        }
    }
}
