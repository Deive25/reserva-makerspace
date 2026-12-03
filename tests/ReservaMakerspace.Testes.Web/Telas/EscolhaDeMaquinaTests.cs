using Bunit;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Web.Componentes;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>O tipo e a máquina em dois seletores, com e sem as opções "Todos" (plano do 1.9, decisão 3).</summary>
public class EscolhaDeMaquinaTests : BunitContext
{
    private static readonly Guid TipoFdm = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid TipoResina = Guid.Parse("11111111-0000-0000-0000-000000000002");
    private static readonly Guid TipoSemMaquina = Guid.Parse("11111111-0000-0000-0000-000000000003");
    private static readonly Guid Fdm1 = Guid.Parse("22222222-0000-0000-0000-000000000001");
    private static readonly Guid Fdm2 = Guid.Parse("22222222-0000-0000-0000-000000000002");
    private static readonly Guid Resina = Guid.Parse("22222222-0000-0000-0000-000000000004");
    private static readonly Guid Scanner = Guid.Parse("22222222-0000-0000-0000-000000000005");

    private static readonly TipoDeEquipamentoResposta[] Tipos =
    [
        new(TipoFdm, "Impressora FDM", 720, true),
        new(TipoResina, "Impressora de resina", 480, true),
        new(TipoSemMaquina, "Cortadora", 60, true),
    ];

    private static readonly EquipamentoResposta[] Maquinas =
    [
        new(Fdm1, "Impressora FDM 1", TipoFdm, "Impressora FDM", true, Dominio.Papel.Usuario, null),
        new(Fdm2, "Impressora FDM 2", TipoFdm, "Impressora FDM", true, Dominio.Papel.Usuario, null),
        new(Resina, "Impressora de resina", TipoResina, "Impressora de resina", false, Dominio.Papel.Usuario, null),
        new(Scanner, "Scanner 3D", TipoResina, "Impressora de resina", false, Dominio.Papel.Usuario, null),
    ];

    private readonly List<Guid?> _escolhas = [];

    private IRenderedComponent<EscolhaDeMaquina> Abrir(Guid? maquina, bool todas, EquipamentoResposta[]? maquinas = null) =>
        Render<EscolhaDeMaquina>(p => p
            .Add(c => c.Tipos, Tipos)
            .Add(c => c.Maquinas, maquinas ?? Maquinas)
            .Add(c => c.MaquinaId, maquina)
            .Add(c => c.OferecerTodas, todas)
            .Add(c => c.AoEscolher, (Guid? id) => { _escolhas.Add(id); }));

    private static List<string> Opcoes(IRenderedComponent<EscolhaDeMaquina> tela, string seletor) =>
        tela.FindAll($"{seletor} option").Select(o => o.TextContent).ToList();

    [Fact]
    public void Sem_Todas_lista_so_os_tipos_com_maquina_e_marca_as_inativas()
    {
        var tela = Abrir(Resina, todas: false);

        Assert.Equal(["Impressora FDM", "Impressora de resina"], Opcoes(tela, "#tipo"));
        Assert.Equal(["Impressora de resina (inativa)", "Scanner 3D (inativa)"], Opcoes(tela, "#maquina"));
        Assert.Equal("Impressora de resina", tela.Find("#tipo option[selected]").TextContent);
        Assert.Equal("Impressora de resina (inativa)", tela.Find("#maquina option[selected]").TextContent);
    }

    [Fact]
    public void Os_dois_seletores_tem_label()
    {
        var tela = Abrir(Fdm1, todas: false);

        Assert.Equal("Tipo", tela.Find("label[for=tipo]").TextContent);
        Assert.Equal("Máquina", tela.Find("label[for=maquina]").TextContent);
    }

    [Fact]
    public void Escolher_a_maquina_avisa_o_id()
    {
        var tela = Abrir(Fdm1, todas: false);

        tela.Find("#maquina").Change(Fdm2.ToString());

        Assert.Equal([Fdm2], _escolhas);
    }

    [Fact]
    public void Trocar_o_tipo_escolhe_a_primeira_se_nenhuma_do_tipo_esta_ativa()
    {
        var tela = Abrir(Fdm1, todas: false);

        tela.Find("#tipo").Change(TipoResina.ToString());

        Assert.Equal([Resina], _escolhas);
    }

    [Fact]
    public void Trocar_o_tipo_prefere_a_maquina_ativa()
    {
        EquipamentoResposta[] maquinas =
        [
            new(Resina, "Resina velha", TipoResina, "Impressora de resina", false, Dominio.Papel.Usuario, null),
            new(Scanner, "Resina nova", TipoResina, "Impressora de resina", true, Dominio.Papel.Usuario, null),
            new(Fdm1, "FDM", TipoFdm, "Impressora FDM", true, Dominio.Papel.Usuario, null),
        ];
        var tela = Abrir(Fdm1, todas: false, maquinas);

        tela.Find("#tipo").Change(TipoResina.ToString());

        Assert.Equal([Scanner], _escolhas);
    }

    [Fact]
    public void Com_Todas_oferece_todos_os_tipos_e_todas_as_maquinas_e_marca_a_opcao_sem_filtro()
    {
        var tela = Abrir(maquina: null, todas: true);

        Assert.Equal(["Todos os tipos", "Impressora FDM", "Impressora de resina"], Opcoes(tela, "#tipo"));
        Assert.Equal(
            ["Todas as máquinas", "Impressora FDM 1", "Impressora FDM 2", "Impressora de resina (inativa)", "Scanner 3D (inativa)"],
            Opcoes(tela, "#maquina"));
        Assert.Equal("Todos os tipos", tela.Find("#tipo option[selected]").TextContent);
        Assert.Equal("Todas as máquinas", tela.Find("#maquina option[selected]").TextContent);
    }

    [Fact]
    public void Com_Todas_a_maquina_escolhida_marca_o_tipo_dela_e_estreita_a_lista()
    {
        var tela = Abrir(Fdm2, todas: true);

        Assert.Equal("Impressora FDM", tela.Find("#tipo option[selected]").TextContent);
        Assert.Equal(["Todas as máquinas", "Impressora FDM 1", "Impressora FDM 2"], Opcoes(tela, "#maquina"));
        Assert.Equal("Impressora FDM 2", tela.Find("#maquina option[selected]").TextContent);
    }

    [Fact]
    public void Com_Todas_voltar_a_Todas_as_maquinas_avisa_null()
    {
        var tela = Abrir(Fdm2, todas: true);

        tela.Find("#maquina").Change("");

        Assert.Equal([(Guid?)null], _escolhas);
    }

    [Fact]
    public void Com_Todas_escolher_so_o_tipo_estreita_as_maquinas_sem_escolher_nenhuma()
    {
        var tela = Abrir(maquina: null, todas: true);

        tela.Find("#tipo").Change(TipoFdm.ToString());

        Assert.Empty(_escolhas);
        Assert.Equal(["Todas as máquinas", "Impressora FDM 1", "Impressora FDM 2"], Opcoes(tela, "#maquina"));
        Assert.Equal("Impressora FDM", tela.Find("#tipo option[selected]").TextContent);
    }

    [Fact]
    public void Com_Todas_trocar_para_o_tipo_de_outra_maquina_volta_a_Todas_as_maquinas()
    {
        var tela = Abrir(Fdm1, todas: true);

        tela.Find("#tipo").Change(TipoResina.ToString());

        Assert.Equal([(Guid?)null], _escolhas);
    }

    [Fact]
    public void Com_Todas_voltar_a_Todos_os_tipos_avisa_null_e_lista_todas_as_maquinas()
    {
        var tela = Abrir(maquina: null, todas: true);
        tela.Find("#tipo").Change(TipoFdm.ToString());

        tela.Find("#tipo").Change("");

        Assert.Equal([(Guid?)null], _escolhas);
        Assert.Equal(5, Opcoes(tela, "#maquina").Count);
    }
}
