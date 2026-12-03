using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Testes.Unidade;

/// <summary>
/// O papel mínimo, a janela e o tipo sem treinamento no <see cref="Reserva.Criar"/> (plano do 1.12, decisões 1, 2, 3 e 5).
/// </summary>
public class ReservaMaquinasEItensTests
{
    private static readonly Guid Pessoa = Guid.NewGuid();

    // Quarta-feira, 2027-03-10, 09h em São Paulo.
    private static readonly DateTimeOffset Agora = new(2027, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    // A segunda-feira seguinte é o dia 15.
    private static DateTimeOffset NoParque(int dia, int hora, int minuto = 0) => new(2027, 3, dia, hora, minuto, 0, SaoPaulo);

    private static Equipamento Maquina(
        Papel papelMinimo = Papel.Usuario,
        JanelaDeDisponibilidade? janela = null,
        bool exigeTreinamento = true,
        bool ativa = true,
        int minutosMaximos = 720) => new()
    {
        Id = Guid.NewGuid(),
        Nome = "Estação de solda 1",
        TipoId = Guid.NewGuid(),
        Tipo = new TipoDeEquipamento
        {
            Nome = "Estação de solda",
            DuracaoMaximaPessoal = TimeSpan.FromMinutes(minutosMaximos),
            ExigeTreinamento = exigeTreinamento,
        },
        Ativo = ativa,
        PapelMinimo = papelMinimo,
        Janela = janela,
    };

    private static JanelaDeDisponibilidade SegQuaSex8as17() =>
        new([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], new TimeOnly(8, 0), new TimeOnly(17, 0));

    private static Reserva Criar(
        Equipamento maquina,
        DateTimeOffset inicio,
        DateTimeOffset fim,
        Papel papel = Papel.Usuario,
        FinalidadeDaReserva finalidade = FinalidadeDaReserva.ProjetoPessoal,
        DateTimeOffset? treinadoAte = null,
        bool semTreinamento = false) =>
        Reserva.Criar(
            maquina,
            Pessoa,
            papel,
            finalidade,
            inicio,
            fim,
            solicitante: finalidade == FinalidadeDaReserva.DemandaDoParque ? "Prof. Daniel" : null,
            descricao: null,
            treinadoAte: semTreinamento ? null : treinadoAte ?? Agora.AddMonths(6),
            reservasPessoaisAtivasEFuturas: 0,
            agora: Agora);

    private static ReservaRecusadaException Recusa(Action acao) => Assert.Throws<ReservaRecusadaException>(acao);

    // --- Papel mínimo ---

    [Fact]
    public void Usuario_numa_maquina_da_Equipe_e_recusado_com_permissao_e_a_Equipe_e_a_Coordenacao_reservam()
    {
        var maquina = Maquina(Papel.Equipe);

        var recusa = Recusa(() => Criar(maquina, NoParque(15, 10), NoParque(15, 11), Papel.Usuario));
        Assert.Equal(MotivoDaRecusa.SemPermissao, recusa.Motivo);
        Assert.Equal("Estação de solda 1: só a Equipe e a Coordenação reservam.", recusa.Message);

        Assert.NotNull(Criar(maquina, NoParque(15, 10), NoParque(15, 11), Papel.Equipe));
        Assert.NotNull(Criar(maquina, NoParque(15, 10), NoParque(15, 11), Papel.Coordenacao));
    }

    [Theory]
    [InlineData(FinalidadeDaReserva.ProjetoPessoal)]
    [InlineData(FinalidadeDaReserva.DemandaDoParque)]
    public void A_Equipe_numa_maquina_so_da_Coordenacao_e_recusada_nas_duas_finalidades_e_a_Coordenacao_reserva(
        FinalidadeDaReserva finalidade)
    {
        var maquina = Maquina(Papel.Coordenacao);

        var recusa = Recusa(() => Criar(maquina, NoParque(15, 10), NoParque(15, 11), Papel.Equipe, finalidade));
        Assert.Equal(MotivoDaRecusa.SemPermissao, recusa.Motivo);
        Assert.Equal("Estação de solda 1: só a Coordenação reserva.", recusa.Message);

        Assert.NotNull(Criar(maquina, NoParque(15, 10), NoParque(15, 11), Papel.Coordenacao, finalidade));
    }

    [Fact]
    public void Usuario_pedindo_demanda_numa_maquina_da_Equipe_recebe_a_mensagem_da_regra_7()
    {
        var recusa = Recusa(() => Criar(
            Maquina(Papel.Equipe), NoParque(15, 10), NoParque(15, 11), Papel.Usuario, FinalidadeDaReserva.DemandaDoParque));

        Assert.Equal(MotivoDaRecusa.SemPermissao, recusa.Motivo);
        Assert.Equal("Só a Equipe e a Coordenação criam uma demanda do parque.", recusa.Message);
    }

    [Fact]
    public void O_papel_minimo_vem_antes_das_regras_de_negocio()
    {
        // Inativa, no passado e sem treinamento: ainda assim a recusa é de permissão.
        var maquina = Maquina(Papel.Equipe, ativa: false);

        var recusa = Recusa(() => Criar(maquina, Agora.AddHours(-2), Agora.AddHours(-1), Papel.Usuario, semTreinamento: true));

        Assert.Equal(MotivoDaRecusa.SemPermissao, recusa.Motivo);
    }

    // --- Janela ---

    [Fact]
    public void Comecar_na_abertura_e_terminar_no_fechamento_e_aceito()
    {
        var maquina = Maquina(janela: SegQuaSex8as17());

        Assert.NotNull(Criar(maquina, NoParque(15, 8), NoParque(15, 17), Papel.Equipe, FinalidadeDaReserva.DemandaDoParque));
        Assert.NotNull(Criar(maquina, NoParque(15, 8), NoParque(15, 10)));
    }

    [Theory]
    [InlineData(15, 7, 59, 15, 10, 0)]
    [InlineData(15, 10, 0, 15, 17, 1)]
    [InlineData(16, 9, 0, 16, 10, 0)]
    [InlineData(15, 16, 0, 16, 9, 0)]
    public void Fora_da_janela_e_regra_de_negocio(int diaInicio, int horaInicio, int minutoInicio, int diaFim, int horaFim, int minutoFim)
    {
        var maquina = Maquina(janela: SegQuaSex8as17());

        var recusa = Recusa(() => Criar(maquina, NoParque(diaInicio, horaInicio, minutoInicio), NoParque(diaFim, horaFim, minutoFim)));

        Assert.Equal(MotivoDaRecusa.RegraDeNegocio, recusa.Motivo);
        Assert.Equal("Estação de solda 1 só aceita reservas seg, qua e sex, das 8h às 17h.", recusa.Message);
    }

    [Fact]
    public void A_demanda_do_parque_tambem_respeita_a_janela()
    {
        var maquina = Maquina(janela: SegQuaSex8as17());

        var recusa = Recusa(() => Criar(maquina, NoParque(16, 9), NoParque(16, 10), Papel.Equipe, FinalidadeDaReserva.DemandaDoParque));

        Assert.Equal(MotivoDaRecusa.RegraDeNegocio, recusa.Motivo);
    }

    [Fact]
    public void Maquina_sem_janela_aceita_reserva_de_12_horas_que_comeca_as_18h()
    {
        var reserva = Criar(Maquina(janela: null), NoParque(15, 18), NoParque(16, 6));

        Assert.Equal(TimeSpan.FromHours(12), reserva.Fim - reserva.Inicio);
    }

    [Fact]
    public void Reserva_das_21h_as_23h_de_segunda_cabe_numa_janela_so_de_segunda_e_nao_numa_so_de_terca()
    {
        var soSegunda = new JanelaDeDisponibilidade([DayOfWeek.Monday], new TimeOnly(8, 0), new TimeOnly(23, 0));
        var soTerca = new JanelaDeDisponibilidade([DayOfWeek.Tuesday], new TimeOnly(8, 0), new TimeOnly(23, 0));
        // Em UTC é 00h–02h de terça.
        var inicio = new DateTimeOffset(2027, 3, 16, 0, 0, 0, TimeSpan.Zero);
        var fim = inicio.AddHours(2);

        Assert.NotNull(Criar(Maquina(janela: soSegunda), inicio, fim));
        Assert.Equal(MotivoDaRecusa.RegraDeNegocio, Recusa(() => Criar(Maquina(janela: soTerca), inicio, fim)).Motivo);
    }

    [Fact]
    public void A_janela_vem_depois_da_regra_2_e_antes_da_regra_3()
    {
        var inativa = Maquina(janela: SegQuaSex8as17(), ativa: false);
        Assert.Contains("inativa", Recusa(() => Criar(inativa, NoParque(16, 9), NoParque(16, 10))).Message);

        var exigeTreinamento = Maquina(janela: SegQuaSex8as17());
        var recusa = Recusa(() => Criar(exigeTreinamento, NoParque(16, 9), NoParque(16, 10), semTreinamento: true));
        Assert.Contains("só aceita reservas", recusa.Message);
    }

    // --- Tipo que não exige treinamento ---

    [Fact]
    public void Tipo_que_nao_exige_treinamento_aceita_quem_nao_tem()
    {
        var item = Maquina(exigeTreinamento: false);

        Assert.NotNull(Criar(item, NoParque(15, 10), NoParque(15, 11), semTreinamento: true));
    }

    [Fact]
    public void Tipo_que_exige_treinamento_recusa_quem_nao_tem_como_antes()
    {
        var recusa = Recusa(() => Criar(Maquina(exigeTreinamento: true), NoParque(15, 10), NoParque(15, 11), semTreinamento: true));

        Assert.Equal(MotivoDaRecusa.RegraDeNegocio, recusa.Motivo);
        Assert.Contains("Sem treinamento válido", recusa.Message);
    }

    [Fact]
    public void O_tipo_que_nao_exige_treinamento_continua_com_a_duracao_maxima_da_regra_5()
    {
        var item = Maquina(exigeTreinamento: false, minutosMaximos: 60);

        var recusa = Recusa(() => Criar(item, NoParque(15, 10), NoParque(15, 12), semTreinamento: true));

        Assert.Contains("duração máxima", recusa.Message);
    }
}
