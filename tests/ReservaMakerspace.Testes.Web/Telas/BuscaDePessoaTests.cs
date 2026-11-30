using System.Net;
using Bunit;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Componentes;

namespace ReservaMakerspace.Testes.Web.Telas;

/// <summary>A busca de pessoa (plano do 1.9, decisão 3): lê a lista uma vez e filtra no navegador por nome ou e-mail.</summary>
public class BuscaDePessoaTests : ContextoDoWeb
{
    private static readonly UsuarioResposta Ana = new(Guid.Parse("00000000-0000-0000-0000-0000000000a1"), "Ana Aluna", "ana@teste.example", Papel.Usuario);
    private static readonly UsuarioResposta Beto = new(Guid.Parse("00000000-0000-0000-0000-0000000000b2"), "Beto Bolsista", "beto@teste.example", Papel.Equipe);
    private static readonly UsuarioResposta Carla = new(Guid.Parse("00000000-0000-0000-0000-0000000000c3"), "Carla Coordenação", "carla@oficina.example", Papel.Coordenacao);
    private static readonly UsuarioResposta OutraAna = new(Guid.Parse("00000000-0000-0000-0000-0000000000a4"), "Ana Aluna", "ana.silva@outro.example", Papel.Usuario);

    private readonly List<UsuarioResposta?> _escolhas = [];

    public BuscaDePessoaTests()
    {
        Api.Responder = pedido => Task.FromResult(
            pedido.Metodo == HttpMethod.Get && pedido.Caminho == "/usuarios"
                ? ManipuladorFalso.Json(HttpStatusCode.OK, new[] { Ana, Beto, Carla, OutraAna })
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    private IRenderedComponent<BuscaDePessoa> Abrir(Action<ComponentParameterCollectionBuilder<BuscaDePessoa>>? ajuste = null)
    {
        var busca = Render<BuscaDePessoa>(p =>
        {
            p.Add(b => b.AoEscolher, (UsuarioResposta? pessoa) => { _escolhas.Add(pessoa); });
            ajuste?.Invoke(p);
        });
        busca.WaitForState(() => busca.FindAll("input").Count > 0 || busca.FindAll("[role=alert]").Count > 0);
        return busca;
    }

    private static List<string> Resultados(IRenderedComponent<BuscaDePessoa> busca) =>
        busca.FindAll(".resultados .pessoa").Select(b => b.TextContent).ToList();

    [Fact]
    public void Le_a_lista_de_usuarios_uma_vez_com_o_token()
    {
        ComSessao();
        var busca = Abrir();

        busca.Find("input").Input("a");
        busca.Find("input").Input("be");
        busca.Find("input").Input("");

        var pedido = Assert.Single(Api.Pedidos);
        Assert.Equal(HttpMethod.Get, pedido.Metodo);
        Assert.Equal("/usuarios", pedido.Caminho);
        Assert.Equal("Bearer token-de-teste", pedido.Autorizacao);
    }

    [Fact]
    public void O_campo_tem_label_e_nada_aparece_antes_de_digitar()
    {
        var busca = Abrir();

        Assert.Equal("Pessoa", busca.Find("label[for=pessoa]").TextContent);
        Assert.Equal("pessoa", busca.Find("input").Id);
        Assert.Empty(busca.FindAll(".resultados"));
    }

    [Fact]
    public void O_rotulo_e_o_id_podem_mudar()
    {
        var busca = Abrir(p => p.Add(b => b.Id, "aluno").Add(b => b.Rotulo, "Aluno"));

        Assert.Equal("Aluno", busca.Find("label[for=aluno]").TextContent);
        Assert.NotNull(busca.Find("input#aluno"));
    }

    [Theory]
    [InlineData("beto", "Beto Bolsista")]
    [InlineData("BOLSISTA", "Beto Bolsista")]
    [InlineData("OFICINA", "Carla Coordenação")]
    [InlineData("carla@", "Carla Coordenação")]
    [InlineData("  beto  ", "Beto Bolsista")]
    public void Acha_pelo_nome_e_pelo_email_sem_diferenciar_maiusculas(string texto, string nome)
    {
        var busca = Abrir();

        busca.Find("input").Input(texto);

        var achado = Assert.Single(Resultados(busca));
        Assert.Contains(nome, achado);
    }

    [Fact]
    public void O_email_separa_duas_pessoas_com_o_mesmo_nome()
    {
        var busca = Abrir();

        busca.Find("input").Input("ana aluna");

        var achados = Resultados(busca);
        Assert.Equal(2, achados.Count);
        Assert.Contains("ana@teste.example", achados[0]);
        Assert.Contains("ana.silva@outro.example", achados[1]);
        Assert.Equal("2 pessoas encontradas", busca.Find(".nota").TextContent);
    }

    [Fact]
    public void Sem_resultado_avisa_que_ninguem_foi_encontrado()
    {
        var busca = Abrir();

        busca.Find("input").Input("zzz");

        Assert.Empty(busca.FindAll(".resultados"));
        Assert.Equal("Ninguém encontrado.", busca.Find(".nota").TextContent);
    }

    [Fact]
    public void Escolher_avisa_a_pessoa_e_mostra_a_escolhida_com_o_botao_para_soltar()
    {
        var busca = Abrir();
        busca.Find("input").Input("beto");

        busca.Find(".resultados .pessoa").Click();

        Assert.Equal([Beto], _escolhas);
        var campo = busca.Find("input");
        Assert.True(campo.HasAttribute("readonly"));
        Assert.Equal("Beto Bolsista (beto@teste.example)", campo.GetAttribute("value"));
        Assert.Empty(busca.FindAll(".resultados"));
        Assert.Equal("Trocar", busca.Find(".escolhida .botao").TextContent);
    }

    [Fact]
    public void Soltar_avisa_null_e_volta_a_busca_vazia()
    {
        var busca = Abrir(p => p.Add(b => b.RotuloDoLimpar, "Todas as pessoas"));
        busca.Find("input").Input("beto");
        busca.Find(".resultados .pessoa").Click();

        Assert.Equal("Todas as pessoas", busca.Find(".escolhida .botao").TextContent);
        busca.Find(".escolhida .botao").Click();

        Assert.Equal([Beto, null], _escolhas);
        var campo = busca.Find("input");
        Assert.False(campo.HasAttribute("readonly"));
        Assert.Equal("", campo.GetAttribute("value") ?? "");
        Assert.Empty(busca.FindAll(".resultados"));
    }

    [Fact]
    public void A_pessoa_da_pagina_aparece_escolhida_quando_a_lista_chega()
    {
        var busca = Abrir(p => p.Add(b => b.PessoaId, Carla.Id));

        Assert.Equal("Carla Coordenação (carla@oficina.example)", busca.Find("input").GetAttribute("value"));
        Assert.Empty(_escolhas);
    }

    [Fact]
    public void Um_id_que_nao_esta_na_lista_deixa_a_busca_vazia()
    {
        var busca = Abrir(p => p.Add(b => b.PessoaId, Guid.NewGuid()));

        Assert.False(busca.Find("input").HasAttribute("readonly"));
    }

    [Fact]
    public void Quando_a_pagina_troca_o_PessoaId_a_busca_acompanha()
    {
        var busca = Abrir(p => p.Add(b => b.PessoaId, Ana.Id));
        Assert.Contains("Ana Aluna", busca.Find("input").GetAttribute("value"));

        busca.Render(p => p.Add(b => b.PessoaId, Beto.Id));
        Assert.Contains("Beto Bolsista", busca.Find("input").GetAttribute("value"));

        busca.Render(p => p.Add(b => b.PessoaId, (Guid?)null));
        Assert.False(busca.Find("input").HasAttribute("readonly"));
        Assert.Single(Api.Pedidos);
    }

    [Fact]
    public void Com_a_lista_da_pagina_nao_pede_a_API()
    {
        var busca = Abrir(p => p.Add(b => b.Pessoas, new List<UsuarioResposta> { Beto }));

        busca.Find("input").Input("b");

        Assert.Single(Resultados(busca));
        Assert.Empty(Api.Pedidos);
    }

    [Fact]
    public void Enquanto_carrega_mostra_o_aviso_de_carregando()
    {
        var liberar = new TaskCompletionSource<HttpResponseMessage>();
        Api.Responder = _ => liberar.Task;

        var busca = Render<BuscaDePessoa>();

        Assert.Equal("Carregando as pessoas…", busca.Find(".carregando").TextContent);
        liberar.SetResult(ManipuladorFalso.Json(HttpStatusCode.OK, new[] { Ana }));
        busca.WaitForElement("input");
    }

    [Fact]
    public void O_erro_da_API_mostra_o_detail_e_Tentar_de_novo_pede_outra_vez()
    {
        var falhar = true;
        Api.Responder = _ => Task.FromResult(falhar
            ? ManipuladorFalso.Json(HttpStatusCode.Forbidden, new { status = 403, detail = "Você não tem acesso a esta lista." })
            : ManipuladorFalso.Json(HttpStatusCode.OK, new[] { Ana }));

        var busca = Render<BuscaDePessoa>();
        busca.WaitForAssertion(() => Assert.Equal("Você não tem acesso a esta lista.", busca.Find("[role=alert]").TextContent));
        falhar = false;
        busca.Find(".botao").Click();

        busca.WaitForElement("input");
        Assert.Equal(2, Api.Pedidos.Count);
    }

    [Fact]
    public void Sem_conexao_mostra_a_mensagem_do_servidor()
    {
        Api.Responder = _ => throw new HttpRequestException("sem rede");

        var busca = Render<BuscaDePessoa>();

        busca.WaitForAssertion(() => Assert.Equal("Não foi possível falar com o servidor.", busca.Find("[role=alert]").TextContent));
    }

    [Fact]
    public void Filtrar_serve_a_pagina_de_pessoas_com_a_mesma_regra()
    {
        var todas = new[] { Ana, Beto, Carla, OutraAna };

        Assert.Equal([Beto], BuscaDePessoa.Filtrar(todas, "BETO"));
        Assert.Equal([Carla], BuscaDePessoa.Filtrar(todas, "oficina"));
        Assert.Equal(todas, BuscaDePessoa.Filtrar(todas, null));
        Assert.Equal(todas, BuscaDePessoa.Filtrar(todas, "  "));
        Assert.Empty(BuscaDePessoa.Filtrar(todas, "zzz"));
    }
}
