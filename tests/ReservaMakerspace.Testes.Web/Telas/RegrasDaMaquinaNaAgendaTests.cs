using Bunit;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using AgendaPage = ReservaMakerspace.Web.Pages.Agenda;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// O que o formulário de reserva diz da máquina (item 9 do Foco do plano do 1.12, decisão 10): a linha de disponibilidade com
/// só as partes que se aplicam e, no lugar do formulário, o aviso da máquina que o papel da pessoa não alcança.
/// </summary>
public class RegrasDaMaquinaNaAgendaTests : ContextoDaAgenda
{
    private static readonly Guid TipoSolda = Guid.Parse("11111111-0000-0000-0000-000000000011");
    private static readonly Guid TipoLaser = Guid.Parse("11111111-0000-0000-0000-000000000012");
    private static readonly Guid TipoRouter = Guid.Parse("11111111-0000-0000-0000-000000000013");
    private static readonly Guid Solda = Guid.Parse("22222222-0000-0000-0000-000000000011");
    private static readonly Guid Laser = Guid.Parse("22222222-0000-0000-0000-000000000012");
    private static readonly Guid Router = Guid.Parse("22222222-0000-0000-0000-000000000013");
    private static readonly Guid Serra = Guid.Parse("22222222-0000-0000-0000-000000000014");
    private static readonly Guid Plotter = Guid.Parse("22222222-0000-0000-0000-000000000015");

    private static readonly JanelaResposta SegASexDas8As18 =
        new([DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday], new TimeOnly(8, 0), new TimeOnly(18, 0));

    public RegrasDaMaquinaNaAgendaTests()
    {
        // Estação de solda: um item (não exige treinamento) com janela, aberto a todos.
        CatalogoDeTipos.Add(new TipoDeEquipamentoResposta(TipoSolda, "Estação de solda", 240, false));
        CatalogoDeTipos.Add(new TipoDeEquipamentoResposta(TipoLaser, "Cortadora a laser", 150, true));
        CatalogoDeTipos.Add(new TipoDeEquipamentoResposta(TipoRouter, "Router CNC", 150, true));
        CatalogoDeMaquinas.Add(new EquipamentoResposta(Solda, "Estação de solda 1", TipoSolda, "Estação de solda", true, Papel.Usuario, SegASexDas8As18));
        // Cortadora: só o papel, sem janela e com treinamento.
        CatalogoDeMaquinas.Add(new EquipamentoResposta(Laser, "Cortadora a laser", TipoLaser, "Cortadora a laser", true, Papel.Equipe, null));
        // Router: só a Coordenação.
        CatalogoDeMaquinas.Add(new EquipamentoResposta(Router, "Router CNC", TipoRouter, "Router CNC", true, Papel.Coordenacao, null));
        // Serra: as três partes, com os dias separados.
        CatalogoDeMaquinas.Add(new EquipamentoResposta(
            Serra, "Serra de fita", TipoRouter, "Router CNC", true, Papel.Equipe,
            new JanelaResposta([DayOfWeek.Friday, DayOfWeek.Monday, DayOfWeek.Wednesday], new TimeOnly(8, 0), new TimeOnly(17, 30))));
        // Plotter: inativa e vedada ao mesmo tempo; vale o aviso da máquina inativa.
        CatalogoDeMaquinas.Add(new EquipamentoResposta(Plotter, "Plotter", TipoLaser, "Cortadora a laser", false, Papel.Equipe, null));
    }

    private IRenderedComponent<AgendaPage> Abrir(Papel papel, Guid maquina)
    {
        ComSessao(NovaResposta(papel));
        return AbrirAgenda($"?maquina={maquina}");
    }

    private static string? Linha(IRenderedComponent<AgendaPage> tela) =>
        tela.FindAll(".regras-da-maquina").SingleOrDefault()?.TextContent;

    private static string Aviso(IRenderedComponent<AgendaPage> tela) => tela.Find(".painel-reserva .alerta-aviso").TextContent.Trim();

    // ---------------------------------------------------------------- a linha de disponibilidade

    [Fact]
    public void A_linha_mostra_a_janela_e_o_sem_treinamento_de_um_item_aberto_a_todos()
    {
        var tela = Abrir(Papel.Usuario, Solda);

        Assert.Equal("Disponível seg–sex, 8h–18h · Sem treinamento", Linha(tela));
        Assert.NotEmpty(tela.FindAll("form"));
    }

    [Fact]
    public void A_linha_mostra_as_tres_partes_na_ordem_janela_papel_treinamento_e_os_dias_separados_saem_listados()
    {
        // Um tipo que exige treinamento não ganha "Sem treinamento": aqui são só a janela e o papel.
        var tela = Abrir(Papel.Equipe, Serra);

        Assert.Equal("Disponível seg, qua e sex, 8h–17h30 · Equipe e Coordenação", Linha(tela));
    }

    [Fact]
    public void A_linha_completa_junta_as_tres_partes_com_ponto_medio()
    {
        var indice = CatalogoDeTipos.FindIndex(t => t.Id == TipoRouter);
        CatalogoDeTipos[indice] = CatalogoDeTipos[indice] with { ExigeTreinamento = false };
        var tela = Abrir(Papel.Equipe, Serra);

        Assert.Equal("Disponível seg, qua e sex, 8h–17h30 · Equipe e Coordenação · Sem treinamento", Linha(tela));
    }

    [Fact]
    public void A_linha_so_com_o_papel_quando_nao_ha_janela_nem_isencao()
    {
        var tela = Abrir(Papel.Equipe, Laser);

        Assert.Equal("Equipe e Coordenação", Linha(tela));
    }

    [Fact]
    public void Sem_janela_sem_restricao_de_papel_e_com_treinamento_nao_ha_linha_nenhuma()
    {
        var tela = Abrir(Papel.Usuario, Fdm1);

        Assert.Null(Linha(tela));
        Assert.NotEmpty(tela.FindAll("form"));
    }

    // ---------------------------------------------------------------- a máquina vedada

    [Fact]
    public void O_usuario_numa_maquina_da_Equipe_ve_o_aviso_no_lugar_do_formulario_e_a_agenda_continua()
    {
        var tela = Abrir(Papel.Usuario, Laser);

        Assert.Equal("Só a Equipe e a Coordenação reservam Cortadora a laser. Peça a um bolsista.", Aviso(tela));
        Assert.Empty(tela.FindAll("form"));
        Assert.Empty(tela.FindAll("#inicio"));
        Assert.Null(Linha(tela));
        Assert.Equal(7, tela.FindAll(".dia-col").Count);
        // A máquina continua na lista de escolha, para a pessoa ver quando ela está livre.
        Assert.Contains(tela.FindAll("#maquina option"), o => o.GetAttribute("value") == Laser.ToString());
    }

    [Fact]
    public void O_usuario_numa_maquina_so_da_Coordenacao_ve_o_aviso_da_Coordenacao()
    {
        var tela = Abrir(Papel.Usuario, Router);

        Assert.Equal("Só a Coordenação reserva Router CNC.", Aviso(tela));
        Assert.Empty(tela.FindAll("form"));
    }

    [Fact]
    public void A_Equipe_numa_maquina_so_da_Coordenacao_ve_o_aviso_da_Coordenacao_e_a_agenda_continua()
    {
        var tela = Abrir(Papel.Equipe, Router);

        Assert.Equal("Só a Coordenação reserva Router CNC.", Aviso(tela));
        Assert.Empty(tela.FindAll("form"));
        Assert.Equal(7, tela.FindAll(".dia-col").Count);
    }

    [Theory]
    [InlineData(Papel.Equipe, "Laser")]
    [InlineData(Papel.Coordenacao, "Laser")]
    [InlineData(Papel.Coordenacao, "Router")]
    [InlineData(Papel.Usuario, "Solda")]
    [InlineData(Papel.Equipe, "Solda")]
    public void Quem_alcanca_o_papel_minimo_ve_o_formulario_e_nenhum_aviso(Papel papel, string maquina)
    {
        var id = maquina switch { "Laser" => Laser, "Router" => Router, _ => Solda };

        var tela = Abrir(papel, id);

        Assert.NotEmpty(tela.FindAll("form"));
        Assert.NotEmpty(tela.FindAll("#inicio"));
        Assert.Empty(tela.FindAll(".painel-reserva .alerta-aviso"));
    }

    [Fact]
    public void A_maquina_inativa_continua_com_o_aviso_dela_mesmo_quando_o_papel_tambem_nao_alcanca()
    {
        var tela = Abrir(Papel.Usuario, Plotter);

        Assert.Equal("A Plotter está inativa e não aceita reservas novas.", Aviso(tela));
    }

    [Fact]
    public void Nenhuma_reserva_sai_para_a_maquina_vedada()
    {
        var tela = Abrir(Papel.Usuario, Laser);

        Assert.Empty(tela.FindAll("button[type=submit]"));
        Assert.Empty(PedidosDeReserva());
    }
}
