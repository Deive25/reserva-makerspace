using System.Net;
using System.Text.Json;
using Bunit;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Contratos.Reservas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web;
using ReservaMakerspace.Web.Comunicacao;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// "Máquinas", a tela da Coordenação (item 6 do Foco do plano do 1.9, decisão 7). Quem está logada é a Carla
/// (Coordenação); o relógio é uma sexta, 27/11/2026, 17:40 em São Paulo.
/// </summary>
public class MaquinasTests : ContextoDoWeb
{
    private static readonly TimeSpan SaoPaulo = TimeSpan.FromHours(-3);

    private static readonly UsuarioResposta Carla = new(Guid.Parse("00000000-0000-0000-0000-0000000000c3"), "Carla Coordenadora", "carla@teste.example", Papel.Coordenacao);

    private static readonly Guid TipoFdm = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid TipoResina = Guid.Parse("11111111-0000-0000-0000-000000000002");
    private static readonly Guid TipoLaser = Guid.Parse("11111111-0000-0000-0000-000000000003");
    private static readonly Guid Fdm1 = Guid.Parse("22222222-0000-0000-0000-000000000001");
    private static readonly Guid Fdm2 = Guid.Parse("22222222-0000-0000-0000-000000000002");
    private static readonly Guid Resina1 = Guid.Parse("22222222-0000-0000-0000-000000000004");
    private static readonly Guid Scanner = Guid.Parse("22222222-0000-0000-0000-000000000005");

    /// <summary>O catálogo da API falsa: os pedidos de criar e alterar mexem nestas listas, e o GET as devolve.</summary>
    private List<TipoDeEquipamentoResposta> TiposDaApi { get; } =
    [
        new(TipoFdm, "Impressora FDM", 720, true),
        new(TipoResina, "Impressora de resina", 480, true),
        new(TipoLaser, "Cortadora a laser", 150, true),
    ];

    private List<EquipamentoResposta> MaquinasDaApi { get; } =
    [
        new(Fdm1, "Impressora FDM 1", TipoFdm, "Impressora FDM", true, Dominio.Papel.Usuario, null),
        new(Fdm2, "Impressora FDM 2", TipoFdm, "Impressora FDM", true, Dominio.Papel.Usuario, null),
        new(Resina1, "Impressora de resina", TipoResina, "Impressora de resina", true, Dominio.Papel.Usuario, null),
        new(Scanner, "Scanner 3D", TipoResina, "Impressora de resina", false, Dominio.Papel.Usuario, null),
    ];

    /// <summary>As respostas dos pedidos que gravam. Quem as troca num teste devolve o 409, o 400 e o resto.</summary>
    private Func<PedidoRegistrado, HttpResponseMessage>? RespostaDoTipo { get; set; }

    private Func<PedidoRegistrado, HttpResponseMessage>? RespostaDaMaquina { get; set; }

    public MaquinasTests()
    {
        Api.Responder = pedido => Task.FromResult(Responder(pedido));
    }

    private HttpResponseMessage Responder(PedidoRegistrado pedido)
    {
        var caminho = pedido.Caminho;
        if (pedido.Metodo == HttpMethod.Get && caminho == "/tipos-de-equipamento")
        {
            return ManipuladorFalso.Json(HttpStatusCode.OK, TiposDaApi);
        }

        if (pedido.Metodo == HttpMethod.Get && caminho == "/equipamentos")
        {
            return ManipuladorFalso.Json(HttpStatusCode.OK, MaquinasDaApi);
        }

        if (caminho.StartsWith("/tipos-de-equipamento", StringComparison.Ordinal) && pedido.Metodo != HttpMethod.Get)
        {
            return RespostaDoTipo?.Invoke(pedido) ?? GravarTipo(pedido);
        }

        if (caminho.StartsWith("/equipamentos", StringComparison.Ordinal) && pedido.Metodo != HttpMethod.Get)
        {
            return RespostaDaMaquina?.Invoke(pedido) ?? GravarMaquina(pedido);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private HttpResponseMessage GravarTipo(PedidoRegistrado pedido)
    {
        var corpo = JsonDocument.Parse(pedido.Corpo!).RootElement;
        var nome = corpo.GetProperty("nome").GetString()!;
        var minutos = corpo.GetProperty("duracaoMaximaPessoalMinutos").GetInt32();
        var exige = corpo.GetProperty("exigeTreinamento").GetBoolean();
        if (pedido.Metodo == HttpMethod.Post)
        {
            var novo = new TipoDeEquipamentoResposta(Guid.NewGuid(), nome, minutos, exige);
            TiposDaApi.Add(novo);
            return ManipuladorFalso.Json(HttpStatusCode.Created, novo);
        }

        var id = Guid.Parse(pedido.Caminho.Split('/')[2]);
        var indice = TiposDaApi.FindIndex(t => t.Id == id);
        TiposDaApi[indice] = new TipoDeEquipamentoResposta(id, nome, minutos, exige);
        return ManipuladorFalso.Json(HttpStatusCode.OK, TiposDaApi[indice]);
    }

    private HttpResponseMessage GravarMaquina(PedidoRegistrado pedido)
    {
        var corpo = JsonDocument.Parse(pedido.Corpo!).RootElement;
        var nome = corpo.GetProperty("nome").GetString()!;
        var tipoId = corpo.GetProperty("tipoId").GetGuid();
        var ativo = corpo.GetProperty("ativo").GetBoolean();
        var tipo = TiposDaApi.First(t => t.Id == tipoId);
        var papel = Enum.Parse<Papel>(corpo.GetProperty("papelMinimo").GetString()!);
        var janela = corpo.GetProperty("janela") is { ValueKind: JsonValueKind.Object } j
            ? JsonSerializer.Deserialize<JanelaResposta>(j.GetRawText(), OpcoesDeJson.Padrao)
            : null;
        if (pedido.Metodo == HttpMethod.Post)
        {
            var nova = new EquipamentoResposta(Guid.NewGuid(), nome, tipoId, tipo.Nome, ativo, papel, janela);
            MaquinasDaApi.Add(nova);
            return ManipuladorFalso.Json(HttpStatusCode.Created, nova);
        }

        var id = Guid.Parse(pedido.Caminho.Split('/')[2]);
        var indice = MaquinasDaApi.FindIndex(m => m.Id == id);
        MaquinasDaApi[indice] = new EquipamentoResposta(id, nome, tipoId, tipo.Nome, ativo, papel, janela);
        return ManipuladorFalso.Json(HttpStatusCode.OK, MaquinasDaApi[indice]);
    }

    private static HttpResponseMessage Problema(HttpStatusCode status, string detalhe, object? extensoes = null)
    {
        var dados = new Dictionary<string, object?> { ["status"] = (int)status, ["detail"] = detalhe };
        if (extensoes is not null)
        {
            foreach (var propriedade in extensoes.GetType().GetProperties())
            {
                dados[char.ToLowerInvariant(propriedade.Name[0]) + propriedade.Name[1..]] = propriedade.GetValue(extensoes);
            }
        }

        return ManipuladorFalso.Json(status, dados);
    }

    private IRenderedComponent<Maquinas> Abrir()
    {
        ComSessao(new RespostaDeLogin("token-de-teste", AgoraInicial.AddMinutes(60), Carla));
        Navegacao.NavigateTo("/maquinas");
        var tela = Render<Maquinas>();
        tela.WaitForState(() => tela.FindAll(".tipos").Count > 0 || tela.FindAll("[role=alert]").Count > 0);
        return tela;
    }

    private static AngleSharp.Dom.IElement Botao(IRenderedComponent<Maquinas> tela, string texto, string? rotulo = null) =>
        tela.FindAll("button").Single(b =>
            b.TextContent.Trim() == texto && (rotulo is null || b.GetAttribute("aria-label") == rotulo));

    private PedidoRegistrado[] Gravacoes(string prefixo) =>
        [.. Api.Pedidos.Where(p => p.Metodo != HttpMethod.Get && p.Caminho.StartsWith(prefixo, StringComparison.Ordinal))];

    private PedidoRegistrado[] Listagens() =>
        [.. Api.Pedidos.Where(p => p.Metodo == HttpMethod.Get && p.Caminho == "/equipamentos")];

    private static JsonElement Corpo(PedidoRegistrado pedido) => JsonDocument.Parse(pedido.Corpo!).RootElement;

    // ---------------------------------------------------------------- a lista

    [Fact]
    public void Mostra_cada_tipo_com_a_duracao_e_as_maquinas_ativas_e_inativas()
    {
        var tela = Abrir();

        Assert.Equal("Máquinas e itens", tela.Find("h1").TextContent);
        var tipos = tela.FindAll(".tipos > li");
        Assert.Equal(3, tipos.Count);
        Assert.Contains("Impressora FDM", tipos[0].QuerySelector(".tipo-nome")!.TextContent);
        Assert.Contains("12 h", tipos[0].QuerySelector(".duracao")!.TextContent);
        Assert.Contains("8 h", tipos[1].QuerySelector(".duracao")!.TextContent);
        Assert.Contains("2 h 30", tipos[2].QuerySelector(".duracao")!.TextContent);

        var maquinasDaResina = tipos[1].QuerySelectorAll(".maquinas > li");
        Assert.Equal(2, maquinasDaResina.Length);
        Assert.Contains("Impressora de resina", maquinasDaResina[0].TextContent);
        Assert.Equal("ativa", maquinasDaResina[0].QuerySelector(".chip")!.TextContent);
        Assert.Contains("Scanner 3D", maquinasDaResina[1].TextContent);
        Assert.Equal("inativa", maquinasDaResina[1].QuerySelector(".chip")!.TextContent);
        Assert.Contains("Nenhuma máquina neste tipo.", tipos[2].TextContent);
    }

    [Fact]
    public void Sem_conexao_mostra_a_mensagem_do_servidor()
    {
        ComSessao(new RespostaDeLogin("token-de-teste", AgoraInicial.AddMinutes(60), Carla));
        Api.Responder = _ => throw new HttpRequestException("sem rede");
        Navegacao.NavigateTo("/maquinas");

        var tela = Render<Maquinas>();

        tela.WaitForAssertion(() => Assert.Contains("Não foi possível falar com o servidor.", tela.Markup));
        Assert.Empty(tela.FindAll(".tipos"));
    }

    // ---------------------------------------------------------------- tipo

    [Fact]
    public void Novo_tipo_converte_horas_e_minutos_em_minutos_e_o_201_recarrega_o_catalogo()
    {
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();

        tela.Find("#tipo-nome").Change("  Fresadora CNC ");
        tela.Find("#tipo-horas").Change("2");
        tela.Find("#tipo-minutos").Change("30");
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/tipos-de-equipamento")));
        var pedido = Gravacoes("/tipos-de-equipamento")[0];
        Assert.Equal(HttpMethod.Post, pedido.Metodo);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        Assert.Equal("{\"nome\":\"Fresadora CNC\",\"duracaoMaximaPessoalMinutos\":150,\"exigeTreinamento\":true}", pedido.Corpo);
        tela.WaitForAssertion(() => Assert.Contains("Tipo Fresadora CNC criado.", tela.Find(".alerta-sucesso[role=status]").TextContent));
        tela.WaitForAssertion(() => Assert.Equal(4, tela.FindAll(".tipos > li").Count));
        Assert.Empty(tela.FindAll("form"));
        Assert.Equal(2, Listagens().Length);
    }

    [Fact]
    public void A_duracao_so_com_minutos_ou_so_com_horas_tambem_vale()
    {
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();
        tela.Find("#tipo-nome").Change("Rápida");
        tela.Find("#tipo-minutos").Change("45");
        tela.Find("form").Submit();
        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/tipos-de-equipamento")));
        Assert.Equal(45, Corpo(Gravacoes("/tipos-de-equipamento")[0]).GetProperty("duracaoMaximaPessoalMinutos").GetInt32());

        Botao(tela, "Novo tipo").Click();
        tela.Find("#tipo-nome").Change("Longa");
        tela.Find("#tipo-horas").Change("168");
        tela.Find("form").Submit();
        tela.WaitForAssertion(() => Assert.Equal(2, Gravacoes("/tipos-de-equipamento").Length));
        Assert.Equal(10_080, Corpo(Gravacoes("/tipos-de-equipamento")[1]).GetProperty("duracaoMaximaPessoalMinutos").GetInt32());
    }

    [Theory]
    [InlineData("0", "10")]
    [InlineData("168", "1")]
    public void Fora_do_limite_aparece_a_mensagem_do_Range_e_nada_e_enviado(string horas, string minutos)
    {
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();
        tela.Find("#tipo-nome").Change("Fresadora CNC");
        tela.Find("#tipo-horas").Change(horas);
        tela.Find("#tipo-minutos").Change(minutos);

        tela.Find("form").Submit();

        tela.WaitForAssertion(() =>
            Assert.Contains("A duração máxima precisa ficar entre 15 minutos e 7 dias.", tela.Find("form").TextContent));
        Assert.Empty(Gravacoes("/tipos-de-equipamento"));
    }

    [Fact]
    public void Sem_nome_e_sem_duracao_a_validacao_avisa_e_nada_e_enviado()
    {
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Informe o nome.", tela.Find("form").TextContent));
        Assert.Contains("Informe a duração máxima.", tela.Find("form").TextContent);
        Assert.Empty(Gravacoes("/tipos-de-equipamento"));
    }

    [Fact]
    public void Todo_campo_do_formulario_do_tipo_tem_label_e_a_nota_diz_que_as_reservas_nao_mudam()
    {
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();

        foreach (var campo in new[] { "tipo-nome", "tipo-horas", "tipo-minutos" })
        {
            Assert.Single(tela.FindAll($"label[for={campo}]"));
        }

        Assert.Contains("A duração nova não muda as reservas já feitas.", tela.Find("form").TextContent);
    }

    [Fact]
    public void Alterar_o_tipo_comeca_com_os_valores_atuais_e_o_PUT_manda_todos_os_campos()
    {
        var tela = Abrir();

        Botao(tela, "Alterar", "Alterar o tipo Cortadora a laser").Click();

        Assert.Equal("Cortadora a laser", tela.Find("#tipo-nome").GetAttribute("value"));
        Assert.Equal("2", tela.Find("#tipo-horas").GetAttribute("value"));
        Assert.Equal("30", tela.Find("#tipo-minutos").GetAttribute("value"));

        tela.Find("#tipo-nome").Change("Cortadora laser CO2");
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/tipos-de-equipamento")));
        var pedido = Gravacoes("/tipos-de-equipamento")[0];
        Assert.Equal(HttpMethod.Put, pedido.Metodo);
        Assert.Equal($"/tipos-de-equipamento/{TipoLaser}", pedido.Caminho);
        Assert.Equal("{\"nome\":\"Cortadora laser CO2\",\"duracaoMaximaPessoalMinutos\":150,\"exigeTreinamento\":true}", pedido.Corpo);
        tela.WaitForAssertion(() => Assert.Contains("Tipo Cortadora laser CO2 alterado.", tela.Find(".alerta-sucesso[role=status]").TextContent));
        tela.WaitForAssertion(() => Assert.Contains("Cortadora laser CO2", tela.Find(".tipos").TextContent));
        Assert.Empty(tela.FindAll("form"));
    }

    [Fact]
    public void Uma_duracao_de_menos_de_uma_hora_comeca_em_0_horas()
    {
        TiposDaApi[2] = TiposDaApi[2] with { DuracaoMaximaPessoalMinutos = 45 };
        var tela = Abrir();

        Botao(tela, "Alterar", "Alterar o tipo Cortadora a laser").Click();

        Assert.Equal("0", tela.Find("#tipo-horas").GetAttribute("value"));
        Assert.Equal("45", tela.Find("#tipo-minutos").GetAttribute("value"));
    }

    [Fact]
    public void O_409_do_nome_repetido_do_tipo_aparece_no_campo_do_nome()
    {
        RespostaDoTipo = _ => Problema(HttpStatusCode.Conflict, "Já existe um tipo com este nome.");
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();
        tela.Find("#tipo-nome").Change("Impressora FDM");
        tela.Find("#tipo-horas").Change("1");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() =>
            Assert.Equal("Já existe um tipo com este nome.", tela.Find("#tipo-nome ~ .validation-message").TextContent));
        Assert.NotEmpty(tela.FindAll("form"));
    }

    [Fact]
    public void O_400_do_tipo_mostra_os_erros_nos_campos()
    {
        RespostaDoTipo = _ => ManipuladorFalso.Json(HttpStatusCode.BadRequest, new
        {
            status = 400,
            errors = new Dictionary<string, string[]> { ["duracaoMaximaPessoalMinutos"] = ["Duração inválida."] },
        });
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();
        tela.Find("#tipo-nome").Change("Fresadora");
        tela.Find("#tipo-horas").Change("1");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Duração inválida.", tela.Find("form").TextContent));
    }

    // ---------------------------------------------------------------- máquina

    [Fact]
    public void Nova_maquina_manda_nome_tipo_e_ativa_e_o_201_recarrega_o_catalogo()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();

        tela.Find("#maquina-nome").Change(" Laser 2 ");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        var pedido = Gravacoes("/equipamentos")[0];
        Assert.Equal(HttpMethod.Post, pedido.Metodo);
        Assert.Equal("/equipamentos", pedido.Caminho);
        Assert.Equal($"{{\"nome\":\"Laser 2\",\"tipoId\":\"{TipoLaser}\",\"ativo\":true,\"papelMinimo\":\"Usuario\",\"janela\":null}}", pedido.Corpo);
        tela.WaitForAssertion(() => Assert.Contains("Máquina Laser 2 criada.", tela.Find(".alerta-sucesso[role=status]").TextContent));
        tela.WaitForAssertion(() => Assert.Contains("Laser 2", tela.Find(".tipos > li:nth-child(3)").TextContent));
        Assert.Empty(tela.FindAll("form"));
        Assert.Equal(2, Listagens().Length);
    }

    [Fact]
    public void Uma_maquina_nova_pode_nascer_inativa()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();
        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());

        tela.Find("#maquina-ativa").Change(false);
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        Assert.False(Corpo(Gravacoes("/equipamentos")[0]).GetProperty("ativo").GetBoolean());
        tela.WaitForAssertion(() => Assert.Equal("inativa", tela.Find(".tipos > li:nth-child(3) .chip").TextContent));
    }

    [Fact]
    public void Sem_nome_e_sem_tipo_a_validacao_avisa_e_nada_e_enviado()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Informe o nome.", tela.Find("form").TextContent));
        Assert.Contains("Informe o tipo de equipamento.", tela.Find("form").TextContent);
        Assert.Empty(Gravacoes("/equipamentos"));
    }

    [Fact]
    public void Todo_campo_do_formulario_da_maquina_tem_label()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();

        foreach (var campo in new[] { "maquina-nome", "maquina-tipo", "maquina-ativa" })
        {
            Assert.Single(tela.FindAll($"label[for={campo}]"));
        }
    }

    [Fact]
    public void Alterar_a_maquina_comeca_com_os_valores_atuais_e_renomear_manda_os_tres_campos()
    {
        var tela = Abrir();

        Botao(tela, "Alterar", "Alterar a máquina Impressora FDM 2").Click();

        Assert.Equal("Impressora FDM 2", tela.Find("#maquina-nome").GetAttribute("value"));
        Assert.Equal(TipoFdm.ToString(), tela.Find("#maquina-tipo option[selected]").GetAttribute("value"));
        Assert.True(tela.Find("#maquina-ativa").HasAttribute("checked"));

        tela.Find("#maquina-nome").Change("Impressora FDM B");
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        var pedido = Gravacoes("/equipamentos")[0];
        Assert.Equal(HttpMethod.Put, pedido.Metodo);
        Assert.Equal($"/equipamentos/{Fdm2}", pedido.Caminho);
        Assert.Equal($"{{\"nome\":\"Impressora FDM B\",\"tipoId\":\"{TipoFdm}\",\"ativo\":true,\"papelMinimo\":\"Usuario\",\"janela\":null}}", pedido.Corpo);
        tela.WaitForAssertion(() => Assert.Contains("Máquina Impressora FDM B alterada.", tela.Find(".alerta-sucesso[role=status]").TextContent));
        tela.WaitForAssertion(() => Assert.Contains("Impressora FDM B", tela.Find(".tipos").TextContent));
    }

    [Fact]
    public void Reativar_uma_maquina_inativa_da_200_e_ela_volta_a_ativa()
    {
        var tela = Abrir();
        Botao(tela, "Alterar", "Alterar a máquina Scanner 3D").Click();
        Assert.False(tela.Find("#maquina-ativa").HasAttribute("checked"));

        tela.Find("#maquina-ativa").Change(true);
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        Assert.True(Corpo(Gravacoes("/equipamentos")[0]).GetProperty("ativo").GetBoolean());
        tela.WaitForAssertion(() => Assert.DoesNotContain("inativa", tela.Find(".tipos").TextContent));
    }

    [Fact]
    public void O_409_do_nome_repetido_da_maquina_aparece_no_campo_do_nome()
    {
        RespostaDaMaquina = _ => Problema(HttpStatusCode.Conflict, "Já existe uma máquina com este nome.");
        var tela = Abrir();
        Botao(tela, "Alterar", "Alterar a máquina Impressora FDM 2").Click();
        tela.Find("#maquina-nome").Change("Impressora FDM 1");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() =>
            Assert.Equal("Já existe uma máquina com este nome.", tela.Find("#maquina-nome ~ .validation-message").TextContent));
        Assert.Empty(tela.FindAll(".conflitos"));
    }

    [Fact]
    public void O_409_dos_conflitos_mostra_o_detail_a_lista_a_dica_e_o_link_das_manutencoes()
    {
        RespostaDaMaquina = _ => Problema(
            HttpStatusCode.Conflict,
            "Há reservas ativas nesta máquina. Cancele-as antes de desativá-la.",
            new
            {
                Conflitos = new[]
                {
                    new ReservaNaAgenda(
                        new DateTimeOffset(2026, 11, 28, 9, 0, 0, SaoPaulo), new DateTimeOffset(2026, 11, 28, 13, 0, 0, SaoPaulo),
                        FinalidadeDaReserva.ProjetoPessoal, Guid.NewGuid(), "Ana Aluna"),
                    new ReservaNaAgenda(
                        new DateTimeOffset(2026, 11, 29, 14, 0, 0, SaoPaulo), new DateTimeOffset(2026, 11, 29, 16, 0, 0, SaoPaulo),
                        FinalidadeDaReserva.DemandaDoParque, Guid.NewGuid(), "Beto Bolsista", "Oficina de robótica"),
                },
            });
        var tela = Abrir();
        Botao(tela, "Alterar", "Alterar a máquina Impressora FDM 2").Click();

        tela.Find("#maquina-ativa").Change(false);
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll(".conflitos")));
        var alerta = tela.Find("form [role=alert]");
        Assert.Contains("Há reservas ativas nesta máquina. Cancele-as antes de desativá-la.", alerta.TextContent);
        var itens = tela.FindAll(".conflitos li");
        Assert.Equal(2, itens.Count);
        Assert.Contains("Sáb 28/11, 09:00–13:00", itens[0].TextContent);
        Assert.Contains("Ana Aluna", itens[0].TextContent);
        Assert.Contains("Projeto pessoal", itens[0].TextContent);
        Assert.Contains("Dom 29/11, 14:00–16:00", itens[1].TextContent);
        Assert.Contains("Beto Bolsista", itens[1].TextContent);
        Assert.Contains("Demanda do parque", itens[1].TextContent);
        Assert.Contains("Para tirar a máquina de uso agora, registre uma manutenção.", tela.Find("form").TextContent);
        var link = tela.Find("form a");
        Assert.Equal($"manutencoes?maquina={Fdm2}", link.GetAttribute("href"));
        Assert.Contains("manutenções", link.TextContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void O_400_da_maquina_mostra_os_erros_nos_campos()
    {
        RespostaDaMaquina = _ => ManipuladorFalso.Json(HttpStatusCode.BadRequest, new
        {
            status = 400,
            errors = new Dictionary<string, string[]> { ["tipoId"] = ["O tipo de equipamento não existe."] },
        });
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();
        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("O tipo de equipamento não existe.", tela.Find("form").TextContent));
    }

    // ---------------------------------------------------------------- exige treinamento (tipo)

    [Fact]
    public void O_tipo_novo_comeca_com_Exige_treinamento_marcada()
    {
        var tela = Abrir();

        Botao(tela, "Novo tipo").Click();

        Assert.True(tela.Find("#tipo-exige-treinamento").HasAttribute("checked"));
        Assert.Single(tela.FindAll("label[for=tipo-exige-treinamento]"));
    }

    [Fact]
    public void Desmarcar_Exige_treinamento_manda_false_e_o_tipo_vira_um_item_na_lista()
    {
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();
        tela.Find("#tipo-nome").Change("Estação de solda");
        tela.Find("#tipo-horas").Change("4");

        tela.Find("#tipo-exige-treinamento").Change(false);
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/tipos-de-equipamento")));
        Assert.False(Corpo(Gravacoes("/tipos-de-equipamento")[0]).GetProperty("exigeTreinamento").GetBoolean());
        tela.WaitForAssertion(() => Assert.Contains("Sem treinamento", tela.Find(".tipos > li:nth-child(4) .duracao").TextContent));
        Assert.DoesNotContain("Sem treinamento", tela.Find(".tipos > li:nth-child(1) .duracao").TextContent);
    }

    [Fact]
    public void Alterar_o_tipo_comeca_com_o_valor_atual_do_Exige_treinamento_e_o_PUT_o_manda()
    {
        TiposDaApi[2] = TiposDaApi[2] with { ExigeTreinamento = false };
        var tela = Abrir();

        Botao(tela, "Alterar", "Alterar o tipo Cortadora a laser").Click();

        Assert.False(tela.Find("#tipo-exige-treinamento").HasAttribute("checked"));
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/tipos-de-equipamento")));
        Assert.False(Corpo(Gravacoes("/tipos-de-equipamento")[0]).GetProperty("exigeTreinamento").GetBoolean());
    }

    [Theory]
    [InlineData("exigeTreinamento")]
    [InlineData("$.exigeTreinamento")]
    public void O_400_do_exigeTreinamento_aparece_no_campo_nos_dois_formatos_de_chave(string chave)
    {
        RespostaDoTipo = _ => ManipuladorFalso.Json(HttpStatusCode.BadRequest, new
        {
            status = 400,
            errors = new Dictionary<string, string[]> { [chave] = ["Informe se o tipo exige treinamento."] },
        });
        var tela = Abrir();
        Botao(tela, "Novo tipo").Click();
        tela.Find("#tipo-nome").Change("Fresadora");
        tela.Find("#tipo-horas").Change("1");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() =>
            Assert.Equal("Informe se o tipo exige treinamento.", tela.Find(".opcao + .validation-message").TextContent));
        Assert.Single(tela.FindAll("form .validation-message"));
        Assert.Empty(tela.FindAll("form [role=alert]"));
    }

    // ---------------------------------------------------------------- papel mínimo e janela (máquina)

    [Fact]
    public void A_maquina_nova_comeca_sempre_disponivel_para_todos_e_o_corpo_manda_janela_null_explicito()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();

        Assert.True(tela.Find("#maquina-sempre").HasAttribute("checked"));
        Assert.Equal("Usuario", tela.Find("#maquina-papel option[selected]").GetAttribute("value"));
        Assert.Empty(tela.FindAll("#maquina-abre"));
        Assert.Empty(tela.FindAll("input[id^=maquina-dia-]"));

        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        var corpo = Corpo(Gravacoes("/equipamentos")[0]);
        Assert.Equal("Usuario", corpo.GetProperty("papelMinimo").GetString());
        Assert.Equal(JsonValueKind.Null, corpo.GetProperty("janela").ValueKind);
    }

    [Fact]
    public void Quem_pode_reservar_oferece_os_tres_papeis_e_manda_o_escolhido()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();

        var opcoes = tela.FindAll("#maquina-papel option");
        Assert.Equal(["Todos", "Equipe e Coordenação", "Só Coordenação"], opcoes.Select(o => o.TextContent));
        Assert.Equal(["Usuario", "Equipe", "Coordenacao"], opcoes.Select(o => o.GetAttribute("value")!));
        Assert.Single(tela.FindAll("label[for=maquina-papel]"));

        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());
        tela.Find("#maquina-papel").Change("Coordenacao");
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        Assert.Equal("Coordenacao", Corpo(Gravacoes("/equipamentos")[0]).GetProperty("papelMinimo").GetString());
    }

    [Fact]
    public void Desmarcar_Sempre_disponivel_mostra_os_sete_dias_com_a_segunda_primeiro_e_os_horarios()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();

        tela.Find("#maquina-sempre").Change(false);

        var dias = tela.FindAll("input[id^=maquina-dia-]");
        Assert.Equal(
            ["maquina-dia-monday", "maquina-dia-tuesday", "maquina-dia-wednesday", "maquina-dia-thursday",
             "maquina-dia-friday", "maquina-dia-saturday", "maquina-dia-sunday"],
            dias.Select(d => d.Id!));
        Assert.Equal(
            ["Seg", "Ter", "Qua", "Qui", "Sex", "Sáb", "Dom"],
            tela.FindAll("label[for^=maquina-dia-]").Select(l => l.TextContent));
        Assert.All(dias, d => Assert.False(d.HasAttribute("checked")));
        Assert.Equal("time", tela.Find("#maquina-abre").GetAttribute("type"));
        Assert.Equal("time", tela.Find("#maquina-fecha").GetAttribute("type"));
        Assert.Single(tela.FindAll("label[for=maquina-abre]"));
        Assert.Single(tela.FindAll("label[for=maquina-fecha]"));
    }

    [Fact]
    public void Os_dias_e_os_horarios_vao_no_formato_da_decisao_8()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();
        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());
        tela.Find("#maquina-papel").Change("Equipe");
        tela.Find("#maquina-sempre").Change(false);

        // Marcados fora de ordem: o corpo sai com a semana na ordem do calendário (segunda primeiro).
        tela.Find("#maquina-dia-friday").Change(true);
        tela.Find("#maquina-dia-monday").Change(true);
        tela.Find("#maquina-dia-wednesday").Change(true);
        tela.Find("#maquina-abre").Change("08:00");
        tela.Find("#maquina-fecha").Change("17:00");
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        Assert.Equal(
            $"{{\"nome\":\"Laser 2\",\"tipoId\":\"{TipoLaser}\",\"ativo\":true,\"papelMinimo\":\"Equipe\"," +
            "\"janela\":{\"dias\":[\"Monday\",\"Wednesday\",\"Friday\"],\"abreAs\":\"08:00\",\"fechaAs\":\"17:00\"}}",
            Gravacoes("/equipamentos")[0].Corpo);
        tela.WaitForAssertion(() => Assert.Contains("seg, qua e sex, 8h–17h", tela.Find(".tipos > li:nth-child(3)").TextContent));
    }

    [Fact]
    public void O_Blazor_entrega_o_horario_com_segundos_e_o_corpo_do_POST_e_do_PUT_sai_sempre_HH_mm()
    {
        // O evento change do input type=time chega ao Blazor como "08:00:00", e não "08:00": o corpo precisa sair "08:00".
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();
        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());
        tela.Find("#maquina-sempre").Change(false);
        tela.Find("#maquina-dia-monday").Change(true);
        tela.Find("#maquina-abre").Change("08:00:00");
        tela.Find("#maquina-fecha").Change("17:00:00");
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        var post = Corpo(Gravacoes("/equipamentos")[0]).GetProperty("janela");
        Assert.Equal("08:00", post.GetProperty("abreAs").GetString());
        Assert.Equal("17:00", post.GetProperty("fechaAs").GetString());
        Assert.Contains("\"abreAs\":\"08:00\",\"fechaAs\":\"17:00\"", Gravacoes("/equipamentos")[0].Corpo);

        tela.WaitForAssertion(() => Assert.Contains("Laser 2", tela.Find(".tipos").TextContent));
        Botao(tela, "Alterar", "Alterar a máquina Laser 2").Click();
        tela.Find("#maquina-abre").Change("09:30:00");
        tela.Find("#maquina-fecha").Change("18:00:00");
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal(2, Gravacoes("/equipamentos").Length));
        var put = Gravacoes("/equipamentos")[1];
        Assert.Equal(HttpMethod.Put, put.Metodo);
        Assert.Contains("\"abreAs\":\"09:30\",\"fechaAs\":\"18:00\"", put.Corpo);
    }

    [Fact]
    public void Voltar_para_Sempre_disponivel_depois_de_preencher_a_janela_manda_janela_null()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();
        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());
        tela.Find("#maquina-sempre").Change(false);
        tela.Find("#maquina-dia-monday").Change(true);
        tela.Find("#maquina-abre").Change("08:00");
        tela.Find("#maquina-fecha").Change("17:00");

        tela.Find("#maquina-sempre").Change(true);
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        Assert.Equal(JsonValueKind.Null, Corpo(Gravacoes("/equipamentos")[0]).GetProperty("janela").ValueKind);
    }

    [Fact]
    public void Alterar_a_maquina_comeca_com_o_papel_e_a_janela_atuais_e_o_PUT_manda_os_dois()
    {
        MaquinasDaApi[1] = MaquinasDaApi[1] with
        {
            PapelMinimo = Papel.Equipe,
            Janela = new JanelaResposta([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], new TimeOnly(8, 0), new TimeOnly(17, 30)),
        };
        var tela = Abrir();

        Botao(tela, "Alterar", "Alterar a máquina Impressora FDM 2").Click();

        Assert.Equal("Equipe", tela.Find("#maquina-papel option[selected]").GetAttribute("value"));
        Assert.False(tela.Find("#maquina-sempre").HasAttribute("checked"));
        Assert.Equal(
            ["maquina-dia-monday", "maquina-dia-wednesday", "maquina-dia-friday"],
            tela.FindAll("input[id^=maquina-dia-][checked]").Select(d => d.Id!));
        Assert.Equal("08:00", tela.Find("#maquina-abre").GetAttribute("value"));
        Assert.Equal("17:30", tela.Find("#maquina-fecha").GetAttribute("value"));

        tela.Find("#maquina-dia-friday").Change(false);
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        var corpo = Corpo(Gravacoes("/equipamentos")[0]);
        Assert.Equal("Equipe", corpo.GetProperty("papelMinimo").GetString());
        var janela = corpo.GetProperty("janela");
        Assert.Equal(["Monday", "Wednesday"], janela.GetProperty("dias").EnumerateArray().Select(d => d.GetString()));
        Assert.Equal("08:00", janela.GetProperty("abreAs").GetString());
        Assert.Equal("17:30", janela.GetProperty("fechaAs").GetString());
    }

    [Fact]
    public void Alterar_uma_maquina_com_janela_para_Sempre_disponivel_manda_janela_null()
    {
        MaquinasDaApi[0] = MaquinasDaApi[0] with
        {
            Janela = new JanelaResposta([DayOfWeek.Saturday], new TimeOnly(9, 0), new TimeOnly(12, 0)),
        };
        var tela = Abrir();
        Botao(tela, "Alterar", "Alterar a máquina Impressora FDM 1").Click();

        tela.Find("#maquina-sempre").Change(true);
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes("/equipamentos")));
        Assert.Equal(JsonValueKind.Null, Corpo(Gravacoes("/equipamentos")[0]).GetProperty("janela").ValueKind);
    }

    [Theory]
    [InlineData("janela.dias", "fieldset.dias + .validation-message")]
    [InlineData("$.janela.dias", "fieldset.dias + .validation-message")]
    [InlineData("$.janela.dias[0]", "fieldset.dias + .validation-message")]
    [InlineData("janela.abreAs", "#maquina-abre ~ .validation-message")]
    [InlineData("$.janela.abreAs", "#maquina-abre ~ .validation-message")]
    [InlineData("janela.fechaAs", "#maquina-fecha ~ .validation-message")]
    [InlineData("$.janela.fechaAs", "#maquina-fecha ~ .validation-message")]
    [InlineData("papelMinimo", "#maquina-papel ~ .validation-message")]
    [InlineData("$.papelMinimo", "#maquina-papel ~ .validation-message")]
    public void O_400_da_janela_e_do_papel_aparece_no_campo_certo_nos_dois_formatos_de_chave(string chave, string seletor)
    {
        RespostaDaMaquina = _ => ManipuladorFalso.Json(HttpStatusCode.BadRequest, new
        {
            status = 400,
            errors = new Dictionary<string, string[]> { [chave] = ["Mensagem do campo."] },
        });
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();
        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());
        tela.Find("#maquina-sempre").Change(false);

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("Mensagem do campo.", tela.Find(seletor).TextContent));
        // Um erro com lugar no formulário não vira o alerta genérico nem a lista dos erros sem campo.
        Assert.Single(tela.FindAll("form .validation-message"));
        Assert.Empty(tela.FindAll("form [role=alert]"));
    }

    [Fact]
    public void O_400_de_uma_chave_que_o_formulario_nao_mostra_vira_um_alerta_do_formulario()
    {
        RespostaDaMaquina = _ => ManipuladorFalso.Json(HttpStatusCode.BadRequest, new
        {
            status = 400,
            errors = new Dictionary<string, string[]> { ["$.janela"] = ["A janela é inválida."] },
        });
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();
        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("A janela é inválida.", tela.Find("form [role=alert]").TextContent));
    }

    [Fact]
    public void A_lista_mostra_a_janela_e_o_papel_so_de_quem_tem_restricao()
    {
        MaquinasDaApi[0] = MaquinasDaApi[0] with
        {
            PapelMinimo = Papel.Equipe,
            Janela = new JanelaResposta(
                [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday], new TimeOnly(8, 0), new TimeOnly(18, 0)),
        };
        MaquinasDaApi[1] = MaquinasDaApi[1] with { PapelMinimo = Papel.Coordenacao };
        MaquinasDaApi[2] = MaquinasDaApi[2] with
        {
            Janela = new JanelaResposta([DayOfWeek.Friday, DayOfWeek.Monday, DayOfWeek.Wednesday], new TimeOnly(8, 0), new TimeOnly(17, 0)),
        };

        var tela = Abrir();

        var fdm = tela.FindAll(".tipos > li:nth-child(1) .maquinas > li");
        Assert.Equal("seg–sex, 8h–18h · Equipe e Coordenação", fdm[0].QuerySelector(".regras")!.TextContent);
        Assert.Equal("Só Coordenação", fdm[1].QuerySelector(".regras")!.TextContent);
        var resina = tela.FindAll(".tipos > li:nth-child(2) .maquinas > li");
        Assert.Equal("seg, qua e sex, 8h–17h", resina[0].QuerySelector(".regras")!.TextContent);
        Assert.Null(resina[1].QuerySelector(".regras"));
    }

    // ---------------------------------------------------------------- um formulário por vez

    [Fact]
    public void Abrir_outro_formulario_fecha_o_aberto()
    {
        var tela = Abrir();

        Botao(tela, "Alterar", "Alterar o tipo Cortadora a laser").Click();
        Assert.Single(tela.FindAll("form"));
        Assert.NotEmpty(tela.FindAll("#tipo-nome"));

        Botao(tela, "Alterar", "Alterar a máquina Scanner 3D").Click();
        Assert.Single(tela.FindAll("form"));
        Assert.Empty(tela.FindAll("#tipo-nome"));
        Assert.NotEmpty(tela.FindAll("#maquina-nome"));

        Botao(tela, "Novo tipo").Click();
        Assert.Single(tela.FindAll("form"));
        Assert.Empty(tela.FindAll("#maquina-nome"));
        Assert.NotEmpty(tela.FindAll("#tipo-nome"));
    }

    [Fact]
    public void Cancelar_fecha_o_formulario_sem_pedido()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();

        Botao(tela, "Cancelar").Click();

        Assert.Empty(tela.FindAll("form"));
        Assert.Empty(Gravacoes("/equipamentos"));
    }

    [Fact]
    public void O_botao_fica_desligado_enquanto_o_pedido_esta_no_ar_e_so_um_pedido_sai()
    {
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var tela = Abrir();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Put ? solta.Task : anterior(pedido);
        Botao(tela, "Alterar", "Alterar a máquina Impressora FDM 2").Click();
        tela.Find("#maquina-nome").Change("Impressora FDM B");

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.True(tela.Find("form button[type=submit]").HasAttribute("disabled")));
        tela.Find("form").Submit();
        Assert.Single(Api.Pedidos, p => p.Metodo == HttpMethod.Put);
        // Com um pedido no ar, os botões que abririam outro formulário também ficam desligados.
        Assert.All(
            tela.FindAll("button").Where(b => b.TextContent.Trim() is "Alterar" or "Novo tipo" or "Nova máquina"),
            b => Assert.True(b.HasAttribute("disabled")));

        solta.SetResult(Problema(HttpStatusCode.Conflict, "Já existe uma máquina com este nome."));
        tela.WaitForAssertion(() => Assert.False(tela.Find("form button[type=submit]").HasAttribute("disabled")));
    }

    [Fact]
    public void Sem_conexao_ao_gravar_mostra_a_mensagem_do_servidor()
    {
        var tela = Abrir();
        Botao(tela, "Nova máquina").Click();
        tela.Find("#maquina-nome").Change("Laser 2");
        tela.Find("#maquina-tipo").Change(TipoLaser.ToString());
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post ? throw new HttpRequestException("sem rede") : anterior(pedido);

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Não foi possível falar com o servidor.", tela.Find("form").TextContent));
    }

    // ---------------------------------------------------------------- o app inteiro (item 1 do Foco)

    private IRenderedComponent<App> AbrirApp(string caminho)
    {
        Navegacao.NavigateTo(caminho);
        return Render<App>();
    }

    [Theory]
    [InlineData(Papel.Usuario)]
    [InlineData(Papel.Equipe)]
    public void O_usuario_e_a_equipe_que_digitam_maquinas_veem_o_aviso_sem_ir_ao_login_e_sem_pedido_a_API(Papel papel)
    {
        ComSessao(NovaResposta(papel));

        var app = AbrirApp("/maquinas");

        app.WaitForAssertion(() => Assert.Contains("Esta página não é do seu papel.", app.Markup));
        Assert.Equal("/maquinas", Caminho);
        Assert.Empty(app.FindAll("form"));
        Assert.Empty(Api.Pedidos);
    }

    [Fact]
    public void A_coordenacao_abre_a_pagina()
    {
        ComSessao(NovaResposta(Papel.Coordenacao));

        var app = AbrirApp("/maquinas");

        app.WaitForAssertion(() => Assert.Equal("Máquinas e itens", app.Find("h1").TextContent));
        Assert.DoesNotContain("Esta página não é do seu papel.", app.Markup);
        Assert.Equal("/maquinas", Caminho);
    }
}
