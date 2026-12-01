using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Contratos.Treinamentos;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Web.Tempo;

namespace ReservaMakerspace.Web.Painel;

/// <summary>Uma linha de "Seus treinamentos": o texto da data, a etiqueta e a classe de cor dela.</summary>
public sealed record LinhaDeTreinamento(string Tipo, string Texto, string Etiqueta, string ClasseDaEtiqueta);

/// <summary>
/// As contas do painel inicial (plano do 1.10, decisão 6), fora do componente para os testes de unidade pegarem as bordas
/// sem renderizar nada. Todas recebem o "agora" ou o "hoje" de quem chama (que vêm do <see cref="TimeProvider"/>), e o dia
/// é o de São Paulo. A API não tem filtro por período, então o corte do dia é feito aqui, no navegador.
/// </summary>
public static class RegrasDoPainel
{
    /// <summary>Quantas reservas o quadro "Suas próximas reservas" mostra.</summary>
    public const int LimiteDeProximas = 3;

    /// <summary>De quantos dias para o vencimento em diante (inclusive) o treinamento ganha a etiqueta "Vence em breve".</summary>
    public const int DiasDoAviso = 30;

    /// <summary>
    /// As ativas que ainda não acabaram (a em andamento inclusive; <c>fim</c> igual ao agora já acabou), em ordem de início,
    /// até <see cref="LimiteDeProximas"/>.
    /// </summary>
    public static List<ReservaResposta> ProximasReservas(IEnumerable<ReservaResposta> reservas, DateTimeOffset agora) =>
        [.. reservas
            .Where(r => r.Situacao == SituacaoDaReserva.Ativa && r.Fim > agora)
            .OrderBy(r => r.Inicio)
            .Take(LimiteDeProximas)];

    /// <summary>
    /// As ativas que cruzam o dia de hoje em São Paulo (de 00:00 a 24:00), em ordem de início. Vale a que começou ontem à noite
    /// e acaba hoje; não vale a que começa amanhã às 00:00 nem a que acabou hoje às 00:00.
    /// </summary>
    public static List<ReservaResposta> ReservasDeHoje(IEnumerable<ReservaResposta> reservas, DateOnly hoje)
    {
        var abre = Horarios.InicioDoDia(hoje);
        var fecha = Horarios.InicioDoDia(hoje.AddDays(1));
        return
        [.. reservas
            .Where(r => r.Situacao == SituacaoDaReserva.Ativa && r.Inicio < fecha && r.Fim > abre)
            .OrderBy(r => r.Inicio)];
    }

    /// <summary>
    /// Um treinamento por tipo: o mais recente (o renovado esconde o antigo), em ordem alfabética do tipo. No empate de data,
    /// vale o que vence mais tarde.
    /// </summary>
    public static List<TreinamentoResposta> MaisRecentePorTipo(IEnumerable<TreinamentoResposta> treinamentos) =>
        [.. treinamentos
            .GroupBy(t => t.TipoId)
            .Select(g => g.OrderByDescending(t => t.RealizadoEm).ThenByDescending(t => t.ValidoAte).First())
            .OrderBy(t => t.TipoNome, StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// O texto e a etiqueta de um treinamento. Os dias até o vencimento se contam no calendário de São Paulo: com 30 dias ou
    /// menos o válido ganha "Vence em breve" (com 31 ainda é só "Válido").
    /// </summary>
    public static LinhaDeTreinamento Descrever(TreinamentoResposta treinamento, DateOnly hoje)
    {
        var tipo = treinamento.TipoNome;
        switch (treinamento.Situacao)
        {
            case SituacaoDoTreinamento.Vencido:
                return new LinhaDeTreinamento(
                    tipo, $"Vencido em {Dia(treinamento.ValidoAte)}", "Vencido", "selo-neutro");

            case SituacaoDoTreinamento.Revogado:
                var quando = treinamento.RevogadoEm is { } em ? $"Revogado em {Dia(em)}" : "Revogado";
                return new LinhaDeTreinamento(tipo, quando, "Revogado", "selo-erro");

            default:
                var validade = Dia(treinamento.ValidoAte);
                var dias = Horarios.DiaDe(treinamento.ValidoAte).DayNumber - hoje.DayNumber;
                if (dias is < 0 or > DiasDoAviso)
                {
                    return new LinhaDeTreinamento(tipo, $"Válido até {validade}", "Válido", "selo-valido");
                }

                var texto = dias switch
                {
                    0 => $"Vence hoje, em {validade}",
                    1 => $"Vence amanhã, em {validade}",
                    _ => $"Vence em {dias} dias, em {validade}",
                };
                return new LinhaDeTreinamento(tipo, texto, "Vence em breve", "selo-aviso");
        }
    }

    /// <summary>"09:00–13:00"; atravessando a meia-noite, "22:00 – Ter 1/12 02:00" (o dia só aparece no fim).</summary>
    public static string Horario(ReservaResposta reserva)
    {
        var inicio = Horarios.ParaSaoPaulo(reserva.Inicio);
        var fim = Horarios.ParaSaoPaulo(reserva.Fim);
        var terminaNoMesmoDia = fim.Date == inicio.Date || (fim.TimeOfDay == TimeSpan.Zero && fim.Date == inicio.Date.AddDays(1));
        return terminaNoMesmoDia
            ? FormatadorEmPortugues.Intervalo(inicio, fim)
            : $"{FormatadorEmPortugues.Hora(inicio)} – {FormatadorEmPortugues.Dia(fim)} {FormatadorEmPortugues.Hora(fim)}";
    }

    /// <summary>"Projeto pessoal" ou "Demanda do parque", e a pessoa para quem é, quando há ("Demanda do parque (para Prof. Daniel)").</summary>
    public static string Finalidade(ReservaResposta reserva)
    {
        var texto = reserva.Finalidade == FinalidadeDaReserva.DemandaDoParque ? "Demanda do parque" : "Projeto pessoal";
        return string.IsNullOrWhiteSpace(reserva.Solicitante) ? texto : $"{texto} (para {reserva.Solicitante})";
    }

    /// <summary>O primeiro nome ("Carla Coordenadora" vira "Carla"); vazio se o nome vier em branco.</summary>
    public static string PrimeiroNome(string? nome) =>
        (nome ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? string.Empty;

    private static string Dia(DateTimeOffset instante) => FormatadorEmPortugues.Data(Horarios.ParaSaoPaulo(instante));
}
