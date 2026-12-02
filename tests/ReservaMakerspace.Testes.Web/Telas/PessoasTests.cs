using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web;
using ReservaMakerspace.Web.Comunicacao;
using ReservaMakerspace.Web.Pages;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>
/// "Pessoas", a tela da Coordenação (item 7 do Foco do plano do 1.9, decisão 8). Quem está logada é a Carla
/// (Coordenação); o relógio é uma sexta, 27/11/2026, 17:40 em São Paulo.
/// </summary>
public class PessoasTests : ContextoDoWeb
{
    private static readonly UsuarioResposta Ana = new(Guid.Parse("00000000-0000-0000-0000-0000000000a1"), "Ana Aluna", "ana@teste.example", Papel.Usuario);
    private static readonly UsuarioResposta Beto = new(Guid.Parse("00000000-0000-0000-0000-0000000000b2"), "Beto Bolsista", "beto@teste.example", Papel.Equipe);
    private static readonly UsuarioResposta Carla = new(Guid.Parse("00000000-0000-0000-0000-0000000000c3"), "Carla Coordenadora", "carla@teste.example", Papel.Coordenacao);
    private static readonly UsuarioResposta Davi = new(Guid.Parse("00000000-0000-0000-0000-0000000000d4"), "Davi Diretor", "davi.diretor@teste.example", Papel.Coordenacao);

    /// <summary>A lista da API falsa: o <c>PUT</c> padrão troca o papel dela, e o <c>GET /usuarios</c> a devolve.</summary>
    private List<UsuarioResposta> DaApi { get; } = [Ana, Beto, Carla, Davi];

    /// <summary>A resposta do <c>PUT /usuarios/{id}/papel</c>; o padrão grava o papel pedido e devolve a pessoa (200).</summary>
    private Func<PedidoRegistrado, HttpResponseMessage>? RespostaDoPapel { get; set; }

    public PessoasTests()
    {
        Api.Responder = pedido => Task.FromResult(Responder(pedido));
    }

    private HttpResponseMessage Responder(PedidoRegistrado pedido)
    {
        if (pedido.Metodo == HttpMethod.Get && pedido.Caminho == "/usuarios")
        {
            return ManipuladorFalso.Json(HttpStatusCode.OK, DaApi);
        }

        if (pedido.Metodo == HttpMethod.Put && pedido.Caminho.StartsWith("/usuarios/", StringComparison.Ordinal) && pedido.Caminho.EndsWith("/papel", StringComparison.Ordinal))
        {
            return RespostaDoPapel?.Invoke(pedido) ?? GravarPapel(pedido);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private HttpResponseMessage GravarPapel(PedidoRegistrado pedido)
    {
        var id = Guid.Parse(pedido.Caminho.Split('/')[2]);
        var papel = Enum.Parse<Papel>(JsonDocument.Parse(pedido.Corpo!).RootElement.GetProperty("papel").GetString()!);
        var indice = DaApi.FindIndex(u => u.Id == id);
        DaApi[indice] = DaApi[indice] with { Papel = papel };
        return ManipuladorFalso.Json(HttpStatusCode.OK, DaApi[indice]);
    }

    private static HttpResponseMessage Problema(HttpStatusCode status, string detalhe) =>
        ManipuladorFalso.Json(status, new Dictionary<string, object?> { ["status"] = (int)status, ["detail"] = detalhe });

    private void ComoCarla() => ComSessao(new RespostaDeLogin("token-de-teste", AgoraInicial.AddMinutes(60), Carla));

    private IRenderedComponent<Pessoas> Abrir()
    {
        ComoCarla();
        Navegacao.NavigateTo("/pessoas");
        var tela = Render<Pessoas>();
        tela.WaitForState(() => tela.FindAll(".pessoas").Count > 0 || tela.FindAll("[role=alert]").Count > 0);
        return tela;
    }

    private static AngleSharp.Dom.IElement Linha(IRenderedComponent<Pessoas> tela, UsuarioResposta pessoa) =>
        tela.FindAll(".pessoas > li").Single(l => l.QuerySelector(".nome")!.TextContent.Contains(pessoa.Nome, StringComparison.Ordinal));

    private static AngleSharp.Dom.IElement Seletor(IRenderedComponent<Pessoas> tela, UsuarioResposta pessoa) =>
        tela.Find($"#papel-{pessoa.Id}");

    private static AngleSharp.Dom.IElement Salvar(IRenderedComponent<Pessoas> tela, UsuarioResposta pessoa) =>
        Linha(tela, pessoa).QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "Salvar");

    private PedidoRegistrado[] Gravacoes() => [.. Api.Pedidos.Where(p => p.Metodo == HttpMethod.Put)];

    private PedidoRegistrado[] Listagens() => [.. Api.Pedidos.Where(p => p.Metodo == HttpMethod.Get && p.Caminho == "/usuarios")];

    /// <summary>A sessão como ficou guardada no armazenamento da aba (o que o próximo carregamento da página leria).</summary>
    private RespostaDeLogin SessaoGuardada() =>
        JsonSerializer.Deserialize<RespostaDeLogin>(Armazenamento.Valores[ServicoDeSessao.Chave], OpcoesDeJson.Padrao)!;

    // ---------------------------------------------------------------- a lista e o filtro

    [Fact]
    public void Lista_nome_email_e_papel_de_cada_pessoa_com_os_rotulos_acentuados()
    {
        var tela = Abrir();

        Assert.Equal("Pessoas", tela.Find("h1").TextContent);
        var linhas = tela.FindAll(".pessoas > li");
        Assert.Equal(4, linhas.Count);
        Assert.Equal("Bearer token-de-teste", Assert.Single(Listagens()).Autorizacao);
        Assert.Contains("Ana Aluna", linhas[0].TextContent);
        Assert.Contains("ana@teste.example", linhas[0].TextContent);
        Assert.Equal("Usuário", linhas[0].QuerySelector(".chip")!.TextContent);
        Assert.Equal("Equipe", linhas[1].QuerySelector(".chip")!.TextContent);
        Assert.Equal("Coordenação", linhas[2].QuerySelector(".chip")!.TextContent);
        Assert.Equal(["Usuário", "Equipe", "Coordenação"], Seletor(tela, Ana).QuerySelectorAll("option").Select(o => o.TextContent).ToArray());
        Assert.Equal("Usuario", Seletor(tela, Ana).QuerySelector("option[selected]")!.GetAttribute("value"));
        Assert.Contains("(você)", Linha(tela, Carla).TextContent);
        Assert.DoesNotContain("(você)", Linha(tela, Ana).TextContent);
    }

    [Fact]
    public void Todo_campo_tem_label()
    {
        var tela = Abrir();

        Assert.Single(tela.FindAll("label[for=filtro]"));
        foreach (var pessoa in DaApi)
        {
            Assert.Single(tela.FindAll($"label[for=papel-{pessoa.Id}]"));
        }
    }

    [Fact]
    public void O_filtro_acha_pela_parte_do_nome_ou_do_email_sem_diferenciar_maiusculas()
    {
        var tela = Abrir();

        tela.Find("#filtro").Input("aLUNA");
        Assert.Single(tela.FindAll(".pessoas > li"));
        Assert.Contains("Ana Aluna", tela.Find(".pessoas").TextContent);

        tela.Find("#filtro").Input("DIRETOR@");
        Assert.Single(tela.FindAll(".pessoas > li"));
        Assert.Contains("Davi Diretor", tela.Find(".pessoas").TextContent);

        tela.Find("#filtro").Input("");
        Assert.Equal(4, tela.FindAll(".pessoas > li").Count);

        tela.Find("#filtro").Input("zzz");
        Assert.Empty(tela.FindAll(".pessoas > li"));
        Assert.Contains("Ninguém encontrado.", tela.Markup);
        Assert.Single(Listagens());
    }

    [Fact]
    public void Sem_conexao_mostra_a_mensagem_do_servidor()
    {
        ComoCarla();
        Api.Responder = _ => throw new HttpRequestException("sem rede");
        Navegacao.NavigateTo("/pessoas");

        var tela = Render<Pessoas>();

        tela.WaitForAssertion(() => Assert.Contains("Não foi possível falar com o servidor.", tela.Markup));
        Assert.Empty(tela.FindAll(".pessoas"));
    }

    // ---------------------------------------------------------------- trocar o papel de outra pessoa

    [Fact]
    public void Salvar_so_liga_quando_o_papel_mudou()
    {
        var tela = Abrir();
        Assert.True(Salvar(tela, Ana).HasAttribute("disabled"));

        Seletor(tela, Ana).Change("Equipe");
        Assert.False(Salvar(tela, Ana).HasAttribute("disabled"));
        Assert.True(Salvar(tela, Beto).HasAttribute("disabled"));

        Seletor(tela, Ana).Change("Usuario");
        Assert.True(Salvar(tela, Ana).HasAttribute("disabled"));
    }

    [Fact]
    public void O_200_manda_o_papel_atualiza_a_linha_e_diz_quem_e_o_que()
    {
        var tela = Abrir();
        Seletor(tela, Ana).Change("Equipe");

        Salvar(tela, Ana).Click();

        tela.WaitForAssertion(() => Assert.Equal("Ana Aluna agora é Equipe.", tela.Find(".alerta-sucesso[role=status]").TextContent));
        var pedido = Assert.Single(Gravacoes());
        Assert.Equal($"/usuarios/{Ana.Id}/papel", pedido.Caminho);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
        Assert.Equal("{\"papel\":\"Equipe\"}", pedido.Corpo);
        Assert.Equal("Equipe", Linha(tela, Ana).QuerySelector(".chip")!.TextContent);
        Assert.True(Salvar(tela, Ana).HasAttribute("disabled"));
        Assert.Empty(tela.FindAll("[role=group]"));
        Assert.Single(Listagens());
    }

    [Fact]
    public void O_rotulo_da_mensagem_e_o_acentuado()
    {
        var tela = Abrir();
        Seletor(tela, Beto).Change("Coordenacao");

        Salvar(tela, Beto).Click();

        tela.WaitForAssertion(() => Assert.Equal("Beto Bolsista agora é Coordenação.", tela.Find(".alerta-sucesso[role=status]").TextContent));
        Assert.Equal("Coordenacao", JsonDocument.Parse(Gravacoes()[0].Corpo!).RootElement.GetProperty("papel").GetString());
    }

    [Fact]
    public void Mudar_o_papel_de_outra_pessoa_nao_mexe_na_sessao()
    {
        var tela = Abrir();
        Seletor(tela, Ana).Change("Equipe");

        Salvar(tela, Ana).Click();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes()));
        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll(".alerta-sucesso")));
        Assert.Equal(Papel.Coordenacao, SessaoGuardada().Usuario.Papel);
    }

    [Fact]
    public void O_409_da_ultima_coordenacao_mostra_o_detail_e_o_seletor_volta_ao_papel_atual()
    {
        RespostaDoPapel = _ => Problema(HttpStatusCode.Conflict, "A última Coordenação não pode perder o papel.");
        var tela = Abrir();
        Seletor(tela, Davi).Change("Equipe");

        Salvar(tela, Davi).Click();

        tela.WaitForAssertion(() => Assert.Equal("A última Coordenação não pode perder o papel.", tela.Find("[role=alert]").TextContent));
        Assert.Equal("Coordenacao", Seletor(tela, Davi).QuerySelector("option[selected]")!.GetAttribute("value"));
        Assert.True(Salvar(tela, Davi).HasAttribute("disabled"));
        Assert.Equal("Coordenação", Linha(tela, Davi).QuerySelector(".chip")!.TextContent);
        Assert.Empty(tela.FindAll(".alerta-sucesso"));
    }

    [Fact]
    public void O_404_mostra_o_detail_e_recarrega_a_lista()
    {
        RespostaDoPapel = _ => Problema(HttpStatusCode.NotFound, "Usuário não encontrado.");
        var tela = Abrir();
        Seletor(tela, Ana).Change("Equipe");

        Salvar(tela, Ana).Click();

        tela.WaitForAssertion(() => Assert.Equal("Usuário não encontrado.", tela.Find("[role=alert]").TextContent));
        tela.WaitForAssertion(() => Assert.Equal(2, Listagens().Length));
    }

    [Fact]
    public void Sem_conexao_ao_salvar_mostra_a_mensagem_do_servidor()
    {
        var tela = Abrir();
        Seletor(tela, Ana).Change("Equipe");
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Put ? throw new HttpRequestException("sem rede") : anterior(pedido);

        Salvar(tela, Ana).Click();

        tela.WaitForAssertion(() => Assert.Equal("Não foi possível falar com o servidor.", tela.Find("[role=alert]").TextContent));
    }

    [Fact]
    public void Os_botoes_ficam_desligados_enquanto_o_pedido_esta_no_ar_e_so_um_pedido_sai()
    {
        var tela = Abrir();
        var solta = new TaskCompletionSource<HttpResponseMessage>();
        var anterior = Api.Responder;
        Api.Responder = pedido => pedido.Metodo == HttpMethod.Put ? solta.Task : anterior(pedido);
        Seletor(tela, Ana).Change("Equipe");
        Seletor(tela, Beto).Change("Usuario");

        Salvar(tela, Ana).Click();

        tela.WaitForAssertion(() => Assert.True(Salvar(tela, Ana).HasAttribute("disabled")));
        Assert.True(Salvar(tela, Beto).HasAttribute("disabled"));
        Assert.Single(Gravacoes());
        solta.SetResult(Problema(HttpStatusCode.Conflict, "A última Coordenação não pode perder o papel."));
        tela.WaitForAssertion(() => Assert.NotEmpty(tela.FindAll("[role=alert]")));
        Assert.Single(Gravacoes());
    }

    // ---------------------------------------------------------------- mudar o próprio papel

    [Fact]
    public void Mudar_o_proprio_papel_pede_a_confirmacao_no_proprio_item_e_Voltar_nao_pede_nada()
    {
        var tela = Abrir();
        Seletor(tela, Carla).Change("Equipe");

        Salvar(tela, Carla).Click();

        var grupo = Linha(tela, Carla).QuerySelector("[role=group]")!;
        Assert.Equal("Confirmar a mudança do seu papel", grupo.GetAttribute("aria-label"));
        Assert.Contains("Você deixa de ser Coordenação e perde o acesso a esta página.", grupo.TextContent);
        Assert.Empty(Gravacoes());

        grupo.QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "Voltar").Click();

        Assert.Empty(tela.FindAll("[role=group]"));
        Assert.Empty(Gravacoes());
    }

    [Fact]
    public void Confirmar_o_proprio_papel_manda_o_pedido_e_atualiza_a_sessao_guardada()
    {
        var tela = Abrir();
        Seletor(tela, Carla).Change("Equipe");
        Salvar(tela, Carla).Click();

        Linha(tela, Carla).QuerySelectorAll("[role=group] button").Single(b => b.TextContent.Trim() == "Sim, mudar meu papel").Click();

        tela.WaitForAssertion(() => Assert.Single(Gravacoes()));
        Assert.Equal($"/usuarios/{Carla.Id}/papel", Gravacoes()[0].Caminho);
        Assert.Equal("{\"papel\":\"Equipe\"}", Gravacoes()[0].Corpo);
        tela.WaitForAssertion(() => Assert.Equal(Papel.Equipe, SessaoGuardada().Usuario.Papel));
        var sessao = SessaoGuardada();
        Assert.Equal("token-de-teste", sessao.Token);
        Assert.Equal(AgoraInicial.AddMinutes(60), sessao.ExpiraEm);
        Assert.Equal(Carla.Id, sessao.Usuario.Id);
        Assert.Contains("Equipe", Armazenamento.Valores[ServicoDeSessao.Chave]);
    }

    [Fact]
    public void Voltar_ao_papel_atual_nao_pede_confirmacao()
    {
        var tela = Abrir();

        Seletor(tela, Carla).Change("Equipe");
        Seletor(tela, Carla).Change("Coordenacao");

        Assert.True(Salvar(tela, Carla).HasAttribute("disabled"));
        Assert.Empty(tela.FindAll("[role=group]"));
        Assert.Empty(Gravacoes());
    }

    [Fact]
    public void O_409_no_proprio_papel_nao_mexe_na_sessao_e_o_seletor_volta()
    {
        RespostaDoPapel = _ => Problema(HttpStatusCode.Conflict, "A última Coordenação não pode perder o papel.");
        var tela = Abrir();
        Seletor(tela, Carla).Change("Equipe");
        Salvar(tela, Carla).Click();

        Linha(tela, Carla).QuerySelectorAll("[role=group] button").Single(b => b.TextContent.Trim() == "Sim, mudar meu papel").Click();

        tela.WaitForAssertion(() => Assert.Equal("A última Coordenação não pode perder o papel.", tela.Find("[role=alert]").TextContent));
        Assert.Equal("Coordenacao", Seletor(tela, Carla).QuerySelector("option[selected]")!.GetAttribute("value"));
        Assert.Empty(tela.FindAll("[role=group]"));
        Assert.Equal(Papel.Coordenacao, SessaoGuardada().Usuario.Papel);
    }

    // ---------------------------------------------------------------- o app inteiro (item 1 do Foco e o item 7)

    private IRenderedComponent<App> AbrirApp(string caminho)
    {
        Navegacao.NavigateTo(caminho);
        return Render<App>();
    }

    [Theory]
    [InlineData(Papel.Usuario)]
    [InlineData(Papel.Equipe)]
    public void O_usuario_e_a_equipe_que_digitam_pessoas_veem_o_aviso_sem_ir_ao_login_e_sem_pedido_a_API(Papel papel)
    {
        ComSessao(NovaResposta(papel));

        var app = AbrirApp("/pessoas");

        app.WaitForAssertion(() => Assert.Contains("Esta página não é do seu papel.", app.Markup));
        Assert.Equal("/pessoas", Caminho);
        Assert.Empty(app.FindAll(".pessoas"));
        Assert.Empty(Api.Pedidos);
    }

    [Fact]
    public void A_coordenacao_abre_a_pagina()
    {
        ComoCarla();

        var app = AbrirApp("/pessoas");

        app.WaitForAssertion(() => Assert.Equal("Pessoas", app.Find("h1").TextContent));
        Assert.DoesNotContain("Esta página não é do seu papel.", app.Markup);
        Assert.Equal("/pessoas", Caminho);
    }

    [Fact]
    public void Depois_do_200_do_proprio_papel_a_pagina_vira_o_aviso_e_o_menu_perde_Pessoas_e_Maquinas()
    {
        ComoCarla();
        var app = AbrirApp("/pessoas");
        app.WaitForState(() => app.FindAll(".pessoas").Count > 0);
        Assert.Contains("Pessoas", app.FindAll("nav a").Select(a => a.TextContent));
        Assert.Contains("Máquinas e itens", app.FindAll("nav a").Select(a => a.TextContent));

        app.Find($"#papel-{Carla.Id}").Change("Equipe");
        app.FindAll(".pessoas > li").Single(l => l.TextContent.Contains("Carla Coordenadora", StringComparison.Ordinal))
            .QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "Salvar").Click();
        app.Find("[role=group] .botao").Click();

        app.WaitForAssertion(() => Assert.Contains("Esta página não é do seu papel.", app.Markup));
        var menu = app.FindAll("nav a").Select(a => a.TextContent).ToList();
        Assert.DoesNotContain("Pessoas", menu);
        Assert.DoesNotContain("Máquinas e itens", menu);
        Assert.Contains("Reservas", menu);
        Assert.Empty(app.FindAll(".pessoas"));
        Assert.Equal("/pessoas", Caminho);
    }
}
