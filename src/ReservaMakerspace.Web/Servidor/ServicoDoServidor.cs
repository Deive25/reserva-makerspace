namespace ReservaMakerspace.Web.Servidor;

/// <summary>Como está o servidor da API, do ponto de vista de quem abriu o app.</summary>
public enum SituacaoDoServidor
{
    /// <summary>Os primeiros segundos: ainda pode responder logo, e não vale assustar quem entra.</summary>
    Verificando,

    /// <summary>A API respondeu em <c>/saude/vivo</c>.</summary>
    Pronto,

    /// <summary>Passaram 3 s sem resposta: o servidor gratuito dorme e está acordando.</summary>
    Acordando,

    /// <summary>Passaram 3 min sem resposta: o app desiste e pede para recarregar.</summary>
    SemResposta,
}

/// <summary>
/// Pergunta à API se ela já acordou (<c>GET /saude/vivo</c>, que não consulta o banco) e guarda a resposta para a faixa
/// e para os botões de entrada (plano do 1.11, decisão 14). O servidor gratuito dorme depois de 15 min sem uso e leva
/// cerca de 1 min para acordar. Todos os tempos vêm do <see cref="TimeProvider"/>, para os testes controlarem o relógio.
/// </summary>
public sealed class ServicoDoServidor(HttpClient http, TimeProvider relogio)
{
    /// <summary>Sem resposta até aqui, a faixa "Acordando o servidor" aparece.</summary>
    public static readonly TimeSpan AteMostrarAFaixa = TimeSpan.FromSeconds(3);

    /// <summary>De quanto em quanto tempo uma nova tentativa começa (a anterior, se ainda pendente, é cancelada).</summary>
    public static readonly TimeSpan EntreTentativas = TimeSpan.FromSeconds(5);

    /// <summary>Depois disto o app desiste.</summary>
    public static readonly TimeSpan AteDesistir = TimeSpan.FromMinutes(3);

    private static readonly TimeSpan Passo = TimeSpan.FromSeconds(1);

    private bool _iniciado;

    public SituacaoDoServidor Situacao { get; private set; } = SituacaoDoServidor.Verificando;

    /// <summary>Os segundos desde que o app começou a perguntar (o "N s" da faixa).</summary>
    public int SegundosDeEspera { get; private set; }

    public bool Pronto => Situacao == SituacaoDoServidor.Pronto;

    /// <summary>Avisa quem mostra a situação (a faixa e o login) para redesenhar.</summary>
    public event Action? Mudou;

    /// <summary>Para os testes e para quem não precisa esperar: a situação já é "pronto" e nenhuma pergunta é feita.</summary>
    public void MarcarComoPronto()
    {
        _iniciado = true;
        Situacao = SituacaoDoServidor.Pronto;
        Mudou?.Invoke();
    }

    /// <summary>Começa a perguntar. Chamado pelos dois layouts; só a primeira chamada tem efeito.</summary>
    public void Iniciar()
    {
        if (_iniciado)
        {
            return;
        }

        _iniciado = true;
        _ = EsperarAsync();
    }

    private async Task EsperarAsync()
    {
        var inicio = relogio.GetUtcNow();
        var proximaTentativa = TimeSpan.Zero;
        Task<bool>? tentativa = null;
        CancellationTokenSource? cancelamento = null;

        try
        {
            while (true)
            {
                var decorrido = relogio.GetUtcNow() - inicio;

                if (tentativa is { IsCompleted: true })
                {
                    var respondeu = await tentativa;
                    tentativa = null;
                    if (respondeu)
                    {
                        Atualizar(SituacaoDoServidor.Pronto, decorrido);
                        return;
                    }
                }

                if (decorrido >= AteDesistir)
                {
                    Atualizar(SituacaoDoServidor.SemResposta, decorrido);
                    return;
                }

                if (decorrido >= proximaTentativa)
                {
                    // Uma tentativa pendente (o servidor segurando o pedido enquanto acorda) dá lugar a uma nova.
                    cancelamento?.Cancel();
                    cancelamento?.Dispose();
                    cancelamento = new CancellationTokenSource();
                    tentativa = PerguntarAsync(cancelamento.Token);
                    proximaTentativa = decorrido + EntreTentativas;
                }

                Atualizar(decorrido >= AteMostrarAFaixa ? SituacaoDoServidor.Acordando : SituacaoDoServidor.Verificando, decorrido);

                // Acorda no próximo segundo ou assim que a tentativa terminar, o que vier primeiro.
                var passo = Task.Delay(Passo, relogio);
                await (tentativa is null ? passo : Task.WhenAny(tentativa, passo));
            }
        }
        finally
        {
            cancelamento?.Cancel();
            cancelamento?.Dispose();
        }
    }

    private async Task<bool> PerguntarAsync(CancellationToken cancelamento)
    {
        try
        {
            using var resposta = await http.GetAsync("saude/vivo", cancelamento);
            return resposta.IsSuccessStatusCode;
        }
        catch (Exception erro) when (erro is HttpRequestException or OperationCanceledException)
        {
            // Sem conexão, CORS ou tentativa cancelada: conta como "ainda não".
            return false;
        }
    }

    private void Atualizar(SituacaoDoServidor situacao, TimeSpan decorrido)
    {
        Situacao = situacao;
        SegundosDeEspera = (int)decorrido.TotalSeconds;
        Mudou?.Invoke();
    }
}
