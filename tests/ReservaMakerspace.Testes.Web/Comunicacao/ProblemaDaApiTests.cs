using System.Net;
using ReservaMakerspace.Web.Comunicacao;

namespace ReservaMakerspace.Testes.Web.Comunicacao;

/// <summary>Os nomes de campo do 400, nos dois formatos de chave da API (plano do 1.12, decisão 8).</summary>
public class ProblemaDaApiTests
{
    private static ProblemaDaApi Problema(HttpStatusCode status, params (string Chave, string Mensagem)[] erros) =>
        new(status, null, erros.ToDictionary(e => e.Chave, e => new[] { e.Mensagem }, StringComparer.OrdinalIgnoreCase), null, null, null);

    [Theory]
    [InlineData("nome", "nome")]
    [InlineData("janela.abreAs", "janela.abreAs")]
    [InlineData("$.janela.abreAs", "janela.abreAs")]
    [InlineData("$.janela.dias[0]", "janela.dias")]
    [InlineData("$.janela.dias[12]", "janela.dias")]
    [InlineData("$.papelMinimo", "papelMinimo")]
    [InlineData("$.exigeTreinamento", "exigeTreinamento")]
    [InlineData("janela", "janela")]
    public void O_nome_do_campo_tira_o_caminho_JSON(string chave, string esperado) =>
        Assert.Equal(esperado, ProblemaDaApi.NomeDoCampo(chave));

    [Fact]
    public void Os_erros_do_campo_juntam_as_duas_formas_da_chave()
    {
        var problema = Problema(
            HttpStatusCode.BadRequest,
            ("janela.dias", "Marque ao menos um dia da semana."),
            ("$.janela.dias[0]", "O dia é inválido."),
            ("$.janela.abreAs", "Use o horário no formato HH:mm, por exemplo 08:00."));

        Assert.Equal(["Marque ao menos um dia da semana.", "O dia é inválido."], problema.ErrosDoCampo("janela.dias").Order());
        Assert.Equal(["Use o horário no formato HH:mm, por exemplo 08:00."], problema.ErrosDoCampo("janela.abreAs"));
        Assert.Empty(problema.ErrosDoCampo("janela.fechaAs"));
    }

    [Fact]
    public void Os_erros_fora_do_formulario_sao_os_das_chaves_que_ele_nao_mostra()
    {
        var problema = Problema(HttpStatusCode.BadRequest, ("$.janela", "A janela é inválida."), ("$.papelMinimo", "Papel inválido."));

        Assert.Equal(["A janela é inválida."], problema.ErrosForaDe(["papelMinimo", "janela.dias"]));
    }

    [Fact]
    public void Fora_de_um_400_nenhum_erro_e_de_campo()
    {
        var problema = Problema(HttpStatusCode.Conflict, ("nome", "Já existe."));

        Assert.Empty(problema.ErrosDoCampo("nome"));
        Assert.Empty(problema.ErrosForaDe([]));
    }
}
