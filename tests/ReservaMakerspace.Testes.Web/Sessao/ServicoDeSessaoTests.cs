using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using ReservaMakerspace.Contratos.Contas;
using ReservaMakerspace.Dominio;
using ReservaMakerspace.Testes.Web.Apoio;
using ReservaMakerspace.Web.Comunicacao;
using ReservaMakerspace.Web.Sessao;

namespace ReservaMakerspace.Testes.Web.Sessao;

/// <summary>A troca do usuário da sessão aberta (plano do 1.9, decisão 8): quem muda o próprio papel.</summary>
public class ServicoDeSessaoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 27, 20, 40, 0, TimeSpan.Zero);
    private static readonly Guid IdDaAna = Guid.Parse("00000000-0000-0000-0000-0000000000a1");

    private readonly ArmazenamentoEmMemoria _armazenamento = new();
    private readonly ServicoDeSessao _servico;

    public ServicoDeSessaoTests()
    {
        _servico = new ServicoDeSessao(_armazenamento, new FakeTimeProvider(Agora));
    }

    private static RespostaDeLogin Resposta(Papel papel) =>
        new("token-de-teste", Agora.AddMinutes(60), new UsuarioResposta(IdDaAna, "Ana Aluna", "ana@teste.example", papel));

    [Fact]
    public async Task Troca_o_usuario_e_mantem_o_token_e_o_expiraEm()
    {
        await _servico.EntrarAsync(Resposta(Papel.Coordenacao));
        var novo = new UsuarioResposta(IdDaAna, "Ana Aluna", "ana@teste.example", Papel.Equipe);

        await _servico.AtualizarUsuarioAsync(novo);

        var sessao = await _servico.ObterAsync();
        Assert.NotNull(sessao);
        Assert.Equal(novo, sessao.Usuario);
        Assert.Equal("token-de-teste", sessao.Token);
        Assert.Equal(Agora.AddMinutes(60), sessao.ExpiraEm);
    }

    [Fact]
    public async Task Grava_no_armazenamento_com_o_papel_novo()
    {
        await _servico.EntrarAsync(Resposta(Papel.Coordenacao));

        await _servico.AtualizarUsuarioAsync(new UsuarioResposta(IdDaAna, "Ana Aluna", "ana@teste.example", Papel.Usuario));

        var gravada = JsonSerializer.Deserialize<RespostaDeLogin>(
            _armazenamento.Valores[ServicoDeSessao.Chave], OpcoesDeJson.Padrao);
        Assert.NotNull(gravada);
        Assert.Equal(Papel.Usuario, gravada.Usuario.Papel);
        Assert.Equal("token-de-teste", gravada.Token);
        Assert.Equal(Agora.AddMinutes(60), gravada.ExpiraEm);
    }

    [Fact]
    public async Task Dispara_Mudou()
    {
        await _servico.EntrarAsync(Resposta(Papel.Coordenacao));
        var avisos = 0;
        _servico.Mudou += () => avisos++;

        await _servico.AtualizarUsuarioAsync(new UsuarioResposta(IdDaAna, "Ana Aluna", "ana@teste.example", Papel.Equipe));

        Assert.Equal(1, avisos);
    }

    [Fact]
    public async Task Sem_sessao_aberta_nao_faz_nada()
    {
        var avisos = 0;
        _servico.Mudou += () => avisos++;

        await _servico.AtualizarUsuarioAsync(new UsuarioResposta(IdDaAna, "Ana Aluna", "ana@teste.example", Papel.Equipe));

        Assert.Equal(0, avisos);
        Assert.Empty(_armazenamento.Valores);
        Assert.Null(await _servico.ObterAsync());
    }

    [Fact]
    public async Task Depois_de_Sair_nao_ressuscita_a_sessao()
    {
        await _servico.EntrarAsync(Resposta(Papel.Coordenacao));
        await _servico.SairAsync();

        await _servico.AtualizarUsuarioAsync(new UsuarioResposta(IdDaAna, "Ana Aluna", "ana@teste.example", Papel.Equipe));

        Assert.Empty(_armazenamento.Valores);
        Assert.Null(await _servico.ObterAsync());
    }
}
