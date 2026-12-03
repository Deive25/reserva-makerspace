using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Contratos.Treinamentos;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web;
using ReservaMakerspace.Web.Comunicacao;
using ReservaMakerspace.Web.Pages;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// "Treinamentos", a tela da Equipe (item 4 do Foco do plano do 1.9, decisão 5). Quem está logado é o Beto (Equipe); o
/// relógio é uma sexta, 27/11/2026, 17:40 em São Paulo.
/// </summary>
public class TreinamentosTests : ContextoDaAgenda
{
    private static readonly UsuarioResposta Ana = new(Guid.Parse("00000000-0000-0000-0000-0000000000a1"), "Ana Aluna", "ana@teste.example", Papel.Usuario);
    private static readonly UsuarioResposta Beto = new(Guid.Parse("00000000-0000-0000-0000-0000000000b2"), "Beto Bolsista", "beto@teste.example", Papel.Equipe);
    private static readonly UsuarioResposta Carla = new(Guid.Parse("00000000-0000-0000-0000-0000000000c3"), "Carla Coordenadora", "carla@teste.example", Papel.Coordenacao);

    /// <summary>O que o <c>GET /treinamentos</c> devolve (a API falsa não filtra: quem confere é o pedido registrado).</summary>
    private List<TreinamentoResposta> DaPessoa { get; } = [];

    private Func<PedidoRegistrado, HttpResponseMessage> RespostaDoRegistro { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

    private Func<PedidoRegistrado, HttpResponseMessage> RespostaDaRevogacao { get; set; } = _ => ManipuladorFalso.Json(HttpStatusCode.OK, new { });

    public TreinamentosTests()
    {
        var catalogo = Api.Responder;
        Api.Responder = pedido =>
        {
            if (pedido.Metodo == HttpMethod.Get && pedido.Caminho == "/treinamentos")
            {
                return Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, DaPessoa));
            }

            if (pedido.Metodo == HttpMethod.Get && pedido.Caminho == "/usuarios")
            {
                return Task.FromResult(ManipuladorFalso.Json(HttpStatusCode.OK, new[] { Ana, Beto, Carla }));
            }

            if (pedido.Metodo == HttpMethod.Post && pedido.Caminho == "/treinamentos")
            {
                return Task.FromResult(RespostaDoRegistro(pedido));
            }

            if (pedido.Metodo == HttpMethod.Post && pedido.Caminho.EndsWith("/revogacao", StringComparison.Ordinal))
            {
                return Task.FromResult(RespostaDaRevogacao(pedido));
            }

            return catalogo(pedido);
        };
    }

    private static TreinamentoResposta Treino(
        SituacaoDoTreinamento situacao,
        DateTimeOffset validoAte,
        string tipo = "Impressora FDM",
        DateTimeOffset? realizadoEm = null,
        string registradoPor = "Beto Bolsista",
        DateTimeOffset? revogadoEm = null,
        string? revogadoPor = null,
        string? motivo = null) =>
        new(
            Guid.NewGuid(), Ana.Id, Ana.Nome, TipoFdm, tipo, realizadoEm ?? AgoraInicial.AddDays(-7), validoAte, situacao,
            registradoPor, revogadoEm, revogadoPor, motivo);

    private static TreinamentoResposta Valido(string tipo = "Impressora FDM") =>
        Treino(SituacaoDoTreinamento.Valido, AgoraInicial.AddYears(1), tipo);

    private void ComoEquipe(UsuarioResposta? quem = null) =>
        ComSessao(new RespostaDeLogin("token-de-teste", AgoraInicial.AddMinutes(60), quem ?? Beto));

    private IRenderedComponent<Treinamentos> Abrir(string consulta = "", UsuarioResposta? quem = null)
    {
        ComoEquipe(quem);
        Navegacao.NavigateTo("/treinamentos" + consulta);
        var tela = Render<Treinamentos>();
        tela.WaitForState(() => tela.FindAll(".lista, .vazio").Count > 0 || tela.FindAll("[role=alert]").Count > 0);
        return tela;
    }

    private PedidoRegistrado[] Pedidos(HttpMethod metodo, string caminho) =>
        [.. Api.Pedidos.Where(p => p.Metodo == metodo && p.Caminho == caminho)];

    private static List<string> Itens(IRenderedComponent<Treinamentos> tela) =>
        tela.FindAll(".item").Select(i => i.TextContent).ToList();

    private static JsonElement Corpo(PedidoRegistrado pedido) => JsonDocument.Parse(pedido.Corpo!).RootElement;

    [Fact]
    public void Sem_pessoa_so_a_busca_aparece_e_nada_e_pedido_alem_da_lista_de_pessoas()
    {
        var tela = Abrir();

        Assert.Equal("Treinamentos", tela.Find("h1").TextContent);
        tela.WaitForElement("#pessoa");
        Assert.Empty(tela.FindAll("#tipo"));
        Assert.Empty(tela.FindAll(".item"));
        Assert.Empty(Pedidos(HttpMethod.Get, "/treinamentos"));
        Assert.Empty(Pedidos(HttpMethod.Get, "/tipos-de-equipamento"));
    }

    [Fact]
    public void A_busca_acha_pelo_nome_e_pelo_email_sem_diferenciar_maiusculas_e_poe_a_pessoa_na_URL()
    {
        var tela = Abrir();
        tela.WaitForElement("#pessoa");

        tela.Find("#pessoa").Input("ANA AL");
        Assert.Single(tela.FindAll(".resultados .pessoa"));

        tela.Find("#pessoa").Input("CARLA@TESTE");
        var achada = Assert.Single(tela.FindAll(".resultados .pessoa"));
        Assert.Contains("Carla Coordenadora", achada.TextContent);

        achada.Click();

        tela.WaitForAssertion(() => Assert.Equal($"/treinamentos?pessoa={Carla.Id}", Caminho));
        tela.WaitForAssertion(() => Assert.Single(Pedidos(HttpMethod.Get, "/treinamentos")));
        Assert.Equal($"?usuarioId={Carla.Id}", Pedidos(HttpMethod.Get, "/treinamentos")[0].Consulta);
    }

    [Fact]
    public void Trocar_solta_a_pessoa_e_volta_a_URL_sem_filtro()
    {
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.WaitForAssertion(() => Assert.Equal("Ana Aluna (ana@teste.example)", tela.Find("#pessoa").GetAttribute("value")));
        Assert.Equal("Trocar", tela.Find(".escolhida .botao").TextContent);

        tela.Find(".escolhida .botao").Click();

        tela.WaitForAssertion(() => Assert.Equal("/treinamentos", Caminho));
        tela.WaitForAssertion(() => Assert.Empty(tela.FindAll(".item")));
        Assert.Empty(tela.FindAll("#tipo"));
    }

    [Fact]
    public void Com_a_pessoa_pede_a_lista_dela_com_o_token_e_mostra_tipo_e_registro()
    {
        DaPessoa.Add(Treino(
            SituacaoDoTreinamento.Valido, new DateTimeOffset(2027, 11, 29, 15, 0, 0, TimeSpan.Zero),
            tipo: "Cortadora a laser", realizadoEm: new DateTimeOffset(2026, 11, 20, 15, 0, 0, TimeSpan.Zero)));

        var tela = Abrir($"?pessoa={Ana.Id}");

        var pedido = Assert.Single(Pedidos(HttpMethod.Get, "/treinamentos"));
        Assert.Equal($"?usuarioId={Ana.Id}", pedido.Consulta);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        var item = Assert.Single(Itens(tela));
        Assert.Contains("Cortadora a laser", item);
        Assert.Contains("Registrado por Beto Bolsista em 20/11/2026", item);
    }

    [Fact]
    public void As_tres_situacoes_aparecem_com_as_datas_certas()
    {
        DaPessoa.Add(Treino(SituacaoDoTreinamento.Valido, new DateTimeOffset(2027, 11, 29, 15, 0, 0, TimeSpan.Zero), tipo: "Tipo válido"));
        DaPessoa.Add(Treino(SituacaoDoTreinamento.Vencido, new DateTimeOffset(2026, 11, 25, 15, 0, 0, TimeSpan.Zero), tipo: "Tipo vencido"));
        DaPessoa.Add(Treino(
            SituacaoDoTreinamento.Revogado, new DateTimeOffset(2027, 6, 1, 15, 0, 0, TimeSpan.Zero), tipo: "Tipo revogado",
            revogadoEm: new DateTimeOffset(2026, 11, 28, 15, 0, 0, TimeSpan.Zero), revogadoPor: "Beto Bolsista", motivo: "Pediu para sair"));

        var tela = Abrir($"?pessoa={Ana.Id}");

        var itens = Itens(tela);
        Assert.Contains("Válido até 29/11/2027", itens.Single(i => i.Contains("Tipo válido")));
        Assert.Contains("Vencido em 25/11/2026", itens.Single(i => i.Contains("Tipo vencido")));
        var revogado = itens.Single(i => i.Contains("Tipo revogado"));
        Assert.Contains("Revogado em 28/11/2026 por Beto Bolsista: Pediu para sair", revogado);
        Assert.DoesNotContain("Válido até", revogado);
    }

    [Fact]
    public void As_datas_viram_no_fuso_de_Sao_Paulo_na_virada_do_dia()
    {
        // 01:00Z e 02:30Z ainda são o dia anterior em São Paulo (UTC-3).
        DaPessoa.Add(Treino(
            SituacaoDoTreinamento.Valido, new DateTimeOffset(2027, 11, 29, 1, 0, 0, TimeSpan.Zero), tipo: "Tipo válido",
            realizadoEm: new DateTimeOffset(2026, 11, 21, 2, 59, 0, TimeSpan.Zero)));
        DaPessoa.Add(Treino(
            SituacaoDoTreinamento.Vencido, new DateTimeOffset(2026, 11, 26, 2, 59, 0, TimeSpan.Zero), tipo: "Tipo vencido"));
        DaPessoa.Add(Treino(
            SituacaoDoTreinamento.Revogado, new DateTimeOffset(2027, 6, 1, 15, 0, 0, TimeSpan.Zero), tipo: "Tipo revogado",
            revogadoEm: new DateTimeOffset(2026, 11, 29, 2, 30, 0, TimeSpan.Zero), revogadoPor: "Beto Bolsista", motivo: "Erro"));

        var tela = Abrir($"?pessoa={Ana.Id}");

        var itens = Itens(tela);
        var valido = itens.Single(i => i.Contains("Tipo válido"));
        Assert.Contains("Válido até 28/11/2027", valido);
        Assert.Contains("em 20/11/2026", valido);
        Assert.Contains("Vencido em 25/11/2026", itens.Single(i => i.Contains("Tipo vencido")));
        Assert.Contains("Revogado em 28/11/2026", itens.Single(i => i.Contains("Tipo revogado")));
    }

    [Fact]
    public void Sem_treinamentos_diz_que_nao_ha_nenhum()
    {
        var tela = Abrir($"?pessoa={Ana.Id}");

        Assert.Contains("Nenhum treinamento registrado para esta pessoa.", tela.Markup);
    }

    [Fact]
    public void O_registro_manda_o_usuario_e_o_tipo_certos_e_o_201_mostra_a_frase_e_recarrega()
    {
        RespostaDoRegistro = _ => ManipuladorFalso.Json(HttpStatusCode.Created, Treino(
            SituacaoDoTreinamento.Valido, new DateTimeOffset(2027, 11, 29, 15, 0, 0, TimeSpan.Zero), tipo: "Impressora de resina"));
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.WaitForAssertion(() => Assert.Equal(3, tela.FindAll("#tipo option").Count));

        tela.Find("#tipo").Change(TipoResina.ToString());
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal(
            "Treinamento de Ana Aluna em Impressora de resina registrado, válido até 29/11/2027.",
            tela.Find(".alerta-sucesso[role=status]").TextContent));
        var pedido = Assert.Single(Pedidos(HttpMethod.Post, "/treinamentos"));
        Assert.Equal(Ana.Id, Corpo(pedido).GetProperty("usuarioId").GetGuid());
        Assert.Equal(TipoResina, Corpo(pedido).GetProperty("tipoId").GetGuid());
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        tela.WaitForAssertion(() => Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length));
    }

    [Fact]
    public void O_registro_nao_oferece_o_tipo_que_nao_exige_treinamento()
    {
        // Um item (a estação de solda) dispensa o treinamento: registrar um seria inútil, e a API recusaria o pedido.
        var tipoSemTreinamento = Guid.Parse("11111111-0000-0000-0000-000000000009");
        CatalogoDeTipos.Add(new TipoDeEquipamentoResposta(tipoSemTreinamento, "Estação de solda", 240, false));
        var tela = Abrir($"?pessoa={Ana.Id}");

        tela.WaitForAssertion(() => Assert.Equal(3, tela.FindAll("#tipo option").Count));

        var opcoes = tela.FindAll("#tipo option").Select(o => o.TextContent).ToList();
        Assert.Equal(["Escolha o tipo", "Impressora FDM", "Impressora de resina"], opcoes);
        Assert.DoesNotContain(tela.FindAll("#tipo option"), o => o.GetAttribute("value") == tipoSemTreinamento.ToString());
    }

    [Fact]
    public void Sem_escolher_o_tipo_a_validacao_do_formulario_avisa_e_nada_e_enviado()
    {
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.WaitForAssertion(() => Assert.Equal(3, tela.FindAll("#tipo option").Count));

        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Informe o tipo de equipamento.", tela.Find(".campo").TextContent));
        Assert.Empty(Pedidos(HttpMethod.Post, "/treinamentos"));
    }

    [Fact]
    public void Para_a_propria_pessoa_o_formulario_nao_aparece_e_nenhum_pedido_sai()
    {
        var tela = Abrir($"?pessoa={Beto.Id}");

        Assert.Equal("Ninguém pode registrar o próprio treinamento.", tela.Find(".registro .alerta-aviso").TextContent);
        Assert.Empty(tela.FindAll("#tipo"));
        Assert.Empty(tela.FindAll("form"));
        Assert.Empty(Pedidos(HttpMethod.Post, "/treinamentos"));
    }

    [Fact]
    public void O_422_mostra_o_detail()
    {
        RespostaDoRegistro = _ => Problema(HttpStatusCode.UnprocessableEntity, "Ninguém pode registrar o próprio treinamento.");
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.WaitForAssertion(() => Assert.Equal(3, tela.FindAll("#tipo option").Count));

        tela.Find("#tipo").Change(TipoFdm.ToString());
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("Ninguém pode registrar o próprio treinamento.", tela.Find("[role=alert]").TextContent));
        Assert.Single(Pedidos(HttpMethod.Get, "/treinamentos"));
    }

    [Fact]
    public void O_400_mostra_os_erros_ao_lado_dos_campos()
    {
        RespostaDoRegistro = _ => Problema(
            HttpStatusCode.BadRequest, "Um ou mais erros de validação ocorreram.",
            new { Errors = new Dictionary<string, string[]> { ["tipoId"] = ["Tipo de equipamento não encontrado."], ["usuarioId"] = ["Pessoa não encontrada."] } });
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.WaitForAssertion(() => Assert.Equal(3, tela.FindAll("#tipo option").Count));

        tela.Find("#tipo").Change(TipoFdm.ToString());
        tela.Find("form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Tipo de equipamento não encontrado.", tela.Find(".campo").TextContent));
        Assert.Contains("Pessoa não encontrada.", tela.Find("form").TextContent);
    }

    [Fact]
    public void O_botao_do_registro_fica_desligado_enquanto_o_pedido_esta_no_ar()
    {
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post && pedido.Caminho == "/treinamentos" ? solta.Task : anterior(pedido);
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.WaitForAssertion(() => Assert.Equal(3, tela.FindAll("#tipo option").Count));
        tela.Find("#tipo").Change(TipoFdm.ToString());

        tela.Find("form").Submit();
        tela.WaitForAssertion(() => Assert.True(tela.Find("form button[type=submit]").HasAttribute("disabled")));
        tela.Find("form").Submit();

        Assert.Single(Pedidos(HttpMethod.Post, "/treinamentos"));
        solta.SetResult(ManipuladorFalso.Json(HttpStatusCode.Created, Valido()));
        tela.WaitForAssertion(() => Assert.False(tela.Find("form button[type=submit]").HasAttribute("disabled")));
    }

    [Fact]
    public void A_revogacao_so_aparece_nos_validos()
    {
        DaPessoa.Add(Treino(SituacaoDoTreinamento.Valido, AgoraInicial.AddYears(1), tipo: "Tipo válido"));
        DaPessoa.Add(Treino(SituacaoDoTreinamento.Vencido, AgoraInicial.AddDays(-2), tipo: "Tipo vencido"));
        DaPessoa.Add(Treino(
            SituacaoDoTreinamento.Revogado, AgoraInicial.AddYears(1), tipo: "Tipo revogado",
            revogadoEm: AgoraInicial.AddDays(-1), revogadoPor: "Beto Bolsista", motivo: "Erro"));

        var tela = Abrir($"?pessoa={Ana.Id}");

        var comBotao = tela.FindAll(".item").Where(i => i.QuerySelector(".botao") is not null).ToList();
        Assert.Contains("Tipo válido", Assert.Single(comBotao).TextContent);
        Assert.Equal("Revogar", comBotao[0].QuerySelector(".botao")!.TextContent);
    }

    [Fact]
    public void Revogar_abre_o_motivo_com_o_aviso_das_reservas_e_exige_o_motivo()
    {
        DaPessoa.Add(Valido());
        var tela = Abrir($"?pessoa={Ana.Id}");

        tela.Find(".item .botao").Click();

        var grupo = tela.Find(".item [role=group]");
        Assert.Contains("As reservas de Ana Aluna que ainda não começaram, nas máquinas deste tipo, serão canceladas.", grupo.TextContent);
        Assert.Equal("Motivo da revogação", grupo.QuerySelector("label")!.TextContent);

        tela.Find(".item form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Informe o motivo.", tela.Find(".item").TextContent));
        Assert.Empty(Pedidos(HttpMethod.Post, $"/treinamentos/{DaPessoa[0].Id}/revogacao"));
    }

    [Fact]
    public void Voltar_fecha_o_motivo_sem_pedido()
    {
        DaPessoa.Add(Valido());
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.Find(".item .botao").Click();

        tela.Find(".item [role=group] .botao-secundario").Click();

        Assert.Empty(tela.FindAll(".item [role=group]"));
        Assert.Equal("Revogar", tela.Find(".item .botao").TextContent);
    }

    [Fact]
    public void A_revogacao_manda_so_o_motivo_e_o_200_recarrega()
    {
        var treinamento = Valido();
        DaPessoa.Add(treinamento);
        var tela = Abrir($"?pessoa={Ana.Id}");
        RespostaDaRevogacao = _ =>
        {
            DaPessoa[0] = treinamento with
            {
                Situacao = SituacaoDoTreinamento.Revogado, RevogadoEm = AgoraInicial, RevogadoPorNome = "Beto Bolsista", MotivoDaRevogacao = "Faltou ao curso",
            };
            return ManipuladorFalso.Json(HttpStatusCode.OK, DaPessoa[0]);
        };

        tela.Find(".item .botao").Click();
        tela.Find(".item input").Change("  Faltou ao curso ");
        tela.Find(".item form").Submit();

        tela.WaitForAssertion(() => Assert.Contains("Revogado em 27/11/2026 por Beto Bolsista: Faltou ao curso", tela.Find(".item").TextContent));
        var pedido = Assert.Single(Pedidos(HttpMethod.Post, $"/treinamentos/{treinamento.Id}/revogacao"));
        Assert.Equal("{\"motivo\":\"Faltou ao curso\"}", pedido.Corpo);
        Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length);
        Assert.Empty(tela.FindAll(".item .botao"));
    }

    [Fact]
    public void O_409_da_revogacao_mostra_o_detail_e_recarrega()
    {
        DaPessoa.Add(Valido());
        var tela = Abrir($"?pessoa={Ana.Id}");
        RespostaDaRevogacao = _ => Problema(HttpStatusCode.Conflict, "O treinamento já foi revogado.");

        tela.Find(".item .botao").Click();
        tela.Find(".item input").Change("Motivo qualquer");
        tela.Find(".item form").Submit();

        tela.WaitForAssertion(() => Assert.Equal("O treinamento já foi revogado.", tela.Find("[role=alert]").TextContent));
        tela.WaitForAssertion(() => Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length));
    }

    [Fact]
    public void O_botao_da_revogacao_fica_desligado_enquanto_o_pedido_esta_no_ar()
    {
        DaPessoa.Add(Valido());
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var tela = Abrir($"?pessoa={Ana.Id}");
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post ? solta.Task : anterior(pedido);

        tela.Find(".item .botao").Click();
        tela.Find(".item input").Change("Motivo");
        tela.Find(".item form").Submit();
        tela.WaitForAssertion(() => Assert.All(tela.FindAll(".item [role=group] .botao"), b => Assert.True(b.HasAttribute("disabled"))));
        tela.Find(".item form").Submit();

        Assert.Single(Api.Pedidos, p => p.Metodo == HttpMethod.Post);
        solta.SetResult(Problema(HttpStatusCode.Conflict, "O treinamento já foi revogado."));
        tela.WaitForAssertion(() => Assert.All(tela.FindAll(".item [role=group] .botao"), b => Assert.False(b.HasAttribute("disabled"))));
    }

    [Fact]
    public void Trocar_de_pessoa_durante_o_registro_nao_mostra_a_frase_na_pessoa_nova()
    {
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post && pedido.Caminho == "/treinamentos" ? solta.Task : anterior(pedido);
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.WaitForAssertion(() => Assert.Equal(3, tela.FindAll("#tipo option").Count));
        tela.Find("#tipo").Change(TipoFdm.ToString());
        tela.Find("form").Submit();
        tela.WaitForAssertion(() => Assert.True(tela.Find("form button[type=submit]").HasAttribute("disabled")));

        tela.InvokeAsync(() => Navegacao.NavigateTo($"/treinamentos?pessoa={Carla.Id}"));
        tela.WaitForAssertion(() => Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length));
        solta.SetResult(ManipuladorFalso.Json(HttpStatusCode.Created, Valido()));

        tela.WaitForAssertion(() => Assert.False(tela.Find("form button[type=submit]").HasAttribute("disabled")));
        Assert.Empty(tela.FindAll(".alerta-sucesso"));
        Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length); // A lista da pessoa nova não foi pedida de novo.
    }

    [Fact]
    public void Trocar_de_pessoa_durante_o_registro_nao_mostra_o_erro_na_pessoa_nova()
    {
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Post && pedido.Caminho == "/treinamentos" ? solta.Task : anterior(pedido);
        var tela = Abrir($"?pessoa={Ana.Id}");
        tela.WaitForAssertion(() => Assert.Equal(3, tela.FindAll("#tipo option").Count));
        tela.Find("#tipo").Change(TipoFdm.ToString());
        tela.Find("form").Submit();
        tela.WaitForAssertion(() => Assert.True(tela.Find("form button[type=submit]").HasAttribute("disabled")));

        tela.InvokeAsync(() => Navegacao.NavigateTo($"/treinamentos?pessoa={Carla.Id}"));
        tela.WaitForAssertion(() => Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length));
        solta.SetResult(Problema(HttpStatusCode.UnprocessableEntity, "Ninguém pode registrar o próprio treinamento."));

        tela.WaitForAssertion(() => Assert.False(tela.Find("form button[type=submit]").HasAttribute("disabled")));
        Assert.Empty(tela.FindAll("[role=alert]"));
    }

    [Fact]
    public void Trocar_de_pessoa_durante_a_revogacao_nao_mostra_a_frase_na_pessoa_nova()
    {
        DaPessoa.Add(Valido());
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var tela = Abrir($"?pessoa={Ana.Id}");
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Caminho.EndsWith("/revogacao", StringComparison.Ordinal) ? solta.Task : anterior(pedido);
        tela.Find(".item .botao").Click();
        tela.Find(".item input").Change("Motivo");
        tela.Find(".item form").Submit();
        tela.WaitForAssertion(() => Assert.True(tela.Find("form button[type=submit]").HasAttribute("disabled")));

        tela.InvokeAsync(() => Navegacao.NavigateTo($"/treinamentos?pessoa={Carla.Id}"));
        tela.WaitForAssertion(() => Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length));
        solta.SetResult(ManipuladorFalso.Json(HttpStatusCode.OK, DaPessoa[0]));

        tela.WaitForAssertion(() => Assert.False(tela.Find("form button[type=submit]").HasAttribute("disabled")));
        Assert.Empty(tela.FindAll(".alerta-sucesso"));
        Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length);
    }

    [Fact]
    public void Trocar_de_pessoa_durante_a_revogacao_nao_mostra_o_erro_na_pessoa_nova()
    {
        DaPessoa.Add(Valido());
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var tela = Abrir($"?pessoa={Ana.Id}");
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Caminho.EndsWith("/revogacao", StringComparison.Ordinal) ? solta.Task : anterior(pedido);
        tela.Find(".item .botao").Click();
        tela.Find(".item input").Change("Motivo");
        tela.Find(".item form").Submit();
        tela.WaitForAssertion(() => Assert.True(tela.Find("form button[type=submit]").HasAttribute("disabled")));

        tela.InvokeAsync(() => Navegacao.NavigateTo($"/treinamentos?pessoa={Carla.Id}"));
        tela.WaitForAssertion(() => Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length));
        solta.SetResult(Problema(HttpStatusCode.Conflict, "O treinamento já foi revogado."));

        tela.WaitForAssertion(() => Assert.False(tela.Find("form button[type=submit]").HasAttribute("disabled")));
        Assert.Empty(tela.FindAll("[role=alert]"));
        Assert.Equal(2, Pedidos(HttpMethod.Get, "/treinamentos").Length);
    }

    [Fact]
    public void O_botao_Revogar_de_cada_item_leva_o_tipo_no_nome_acessivel()
    {
        DaPessoa.Add(Valido("Impressora FDM"));
        DaPessoa.Add(Valido("Cortadora a laser"));

        var tela = Abrir($"?pessoa={Ana.Id}");

        var botoes = tela.FindAll(".item .botao");
        Assert.Equal(["Revogar o treinamento de Impressora FDM", "Revogar o treinamento de Cortadora a laser"], botoes.Select(b => b.GetAttribute("aria-label")));
        Assert.All(botoes, b => Assert.Equal("Revogar", b.TextContent));
    }

    [Fact]
    public void Sem_conexao_mostra_a_mensagem_do_servidor()
    {
        ComoEquipe();
        Api.Responder = _ => throw new HttpRequestException("sem rede");
        Navegacao.NavigateTo($"/treinamentos?pessoa={Ana.Id}");

        var tela = Render<Treinamentos>();

        tela.WaitForAssertion(() => Assert.Contains("Não foi possível falar com o servidor.", tela.Markup));
        Assert.Empty(tela.FindAll(".item"));
    }

    // O app inteiro: o roteador, o papel da página e o NotAuthorized (item 1 do Foco).
    private IRenderedComponent<App> AbrirApp(string caminho)
    {
        Navegacao.NavigateTo(caminho);
        return Render<App>();
    }

    [Fact]
    public void O_usuario_que_digita_treinamentos_ve_o_aviso_sem_ir_ao_login_e_sem_pedido_a_API()
    {
        ComSessao(NovaResposta(Papel.Usuario));

        var app = AbrirApp("/treinamentos");

        app.WaitForAssertion(() => Assert.Contains("Esta página não é do seu papel.", app.Markup));
        Assert.Equal("/treinamentos", Caminho);
        Assert.Empty(app.FindAll("#pessoa"));
        Assert.Empty(Api.Pedidos);
    }

    [Theory]
    [InlineData(Papel.Equipe)]
    [InlineData(Papel.Coordenacao)]
    public void A_equipe_e_a_coordenacao_abrem_a_pagina(Papel papel)
    {
        ComSessao(NovaResposta(papel));

        var app = AbrirApp("/treinamentos");

        app.WaitForAssertion(() => Assert.Equal("Treinamentos", app.Find("h1").TextContent));
        Assert.DoesNotContain("Esta página não é do seu papel.", app.Markup);
        Assert.Equal("/treinamentos", Caminho);
    }
}
