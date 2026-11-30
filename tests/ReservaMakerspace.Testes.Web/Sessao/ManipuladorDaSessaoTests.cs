using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>O cabeçalho <c>Authorization</c>, o 401 e o usuário montado a partir da sessão (item 3 do Foco).</summary>
public class ManipuladorDaSessaoTests : ContextoDoWeb
{
    private HttpClient Http => Services.GetRequiredService<HttpClient>();

    public ManipuladorDaSessaoTests()
    {
        Api.Responder = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }

    [Fact]
    public async Task Toda_chamada_autenticada_leva_o_token_no_Authorization()
    {
        ComSessao();

        await Http.GetAsync("equipamentos", TestContext.Current.CancellationToken);
        await Http.PostAsync("reservas/abc/cancelamento", content: null, TestContext.Current.CancellationToken);

        Assert.Equal(2, Api.Pedidos.Count);
        Assert.All(Api.Pedidos, p => Assert.Equal("Bearer token-de-teste", p.Autorizacao));
    }

    [Fact]
    public async Task O_login_nao_leva_o_Authorization_nem_com_sessao_aberta()
    {
        ComSessao();

        await Http.PostAsJsonAsync("auth/login", new { email = "a@b.c", senha = "x" }, TestContext.Current.CancellationToken);

        Assert.Null(Assert.Single(Api.Pedidos).Autorizacao);
    }

    [Fact]
    public async Task Sem_sessao_nenhum_token_e_enviado()
    {
        await Http.GetAsync("equipamentos", TestContext.Current.CancellationToken);

        Assert.Null(Assert.Single(Api.Pedidos).Autorizacao);
    }

    [Fact]
    public async Task O_token_vencido_nao_e_enviado()
    {
        ComSessao(NovaResposta(expiraEm: AgoraInicial.AddMinutes(1)));
        Relogio.Advance(TimeSpan.FromMinutes(2));

        await Http.GetAsync("equipamentos", TestContext.Current.CancellationToken);

        Assert.Null(Assert.Single(Api.Pedidos).Autorizacao);
        Assert.Empty(Armazenamento.Valores);
    }

    [Fact]
    public async Task O_401_de_uma_chamada_autenticada_limpa_a_sessao_e_marca_o_motivo_expirou()
    {
        ComSessao();
        Api.Responder = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var resposta = await Http.GetAsync("me/reservas", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Empty(Armazenamento.Valores);
        // Quem leva ao login é o RedirecionarParaLogin (testado com o app inteiro), não o manipulador.
        Assert.Equal(MotivoDoFimDaSessao.Expirou, Services.GetRequiredService<ServicoDeSessao>().Motivo);
    }

    [Fact]
    public async Task O_401_do_proprio_login_e_senha_errada_e_nao_derruba_a_sessao()
    {
        ComSessao();
        Api.Responder = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));

        await Http.PostAsJsonAsync("auth/login", new { email = "a@b.c", senha = "x" }, TestContext.Current.CancellationToken);

        Assert.Single(Armazenamento.Valores);
        Assert.DoesNotContain("motivo", Caminho);
    }

    [Theory]
    [InlineData(Papel.Usuario)]
    [InlineData(Papel.Equipe)]
    [InlineData(Papel.Coordenacao)]
    public async Task O_usuario_autenticado_leva_o_nome_o_e_mail_e_o_papel_pelo_nome_do_enum(Papel papel)
    {
        ComSessao(NovaResposta(papel, "Beto Equipe"));
        var provedor = Services.GetRequiredService<AuthenticationStateProvider>();

        var estado = await provedor.GetAuthenticationStateAsync();

        var usuario = estado.User;
        Assert.True(usuario.Identity!.IsAuthenticated);
        Assert.Equal("Beto Equipe", usuario.Identity.Name);
        Assert.Equal("ana@teste.example", usuario.FindFirst(ClaimTypes.Email)?.Value);
        Assert.Equal(papel.ToString(), usuario.FindFirst(ClaimTypes.Role)?.Value);
        Assert.True(usuario.IsInRole(papel.ToString()));
        Assert.False(usuario.IsInRole("OutroPapel"));
    }

    [Fact]
    public async Task Sem_sessao_o_usuario_nao_esta_autenticado()
    {
        var provedor = Services.GetRequiredService<AuthenticationStateProvider>();

        var estado = await provedor.GetAuthenticationStateAsync();

        Assert.False(estado.User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task Entrar_e_sair_avisam_o_provedor_de_autenticacao()
    {
        var provedor = Services.GetRequiredService<AuthenticationStateProvider>();
        var sessao = Services.GetRequiredService<ServicoDeSessao>();
        var estados = new List<bool>();
        provedor.AuthenticationStateChanged += async tarefa => estados.Add((await tarefa).User.Identity!.IsAuthenticated);

        await sessao.EntrarAsync(NovaResposta());
        await sessao.SairAsync();

        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal([true, false], estados);
    }
}
