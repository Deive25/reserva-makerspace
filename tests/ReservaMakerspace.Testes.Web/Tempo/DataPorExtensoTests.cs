using System.Globalization;
using ReservaMakerspace.Web.Tempo;

namespace ReservaMakerspace.Testes.Web.Tempo;

/// <summary>A data do painel (item 7 do Foco do plano do 1.10): escrita à mão, igual em qualquer cultura.</summary>
public class DataPorExtensoTests
{
    [Fact]
    public void Terca_1_de_dezembro_de_2026()
    {
        Assert.Equal("Terça, 1 de dezembro", FormatadorEmPortugues.DataPorExtenso(new DateOnly(2026, 12, 1)));
    }

    [Fact]
    public void Os_sete_dias_da_semana_saem_por_extenso_sem_feira()
    {
        var segunda = new DateOnly(2026, 11, 23);

        var nomes = Enumerable.Range(0, 7)
            .Select(i => FormatadorEmPortugues.DataPorExtenso(segunda.AddDays(i)).Split(',')[0]);

        Assert.Equal(["Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado", "Domingo"], nomes);
    }

    [Fact]
    public void Os_doze_meses_saem_por_extenso_em_minusculas()
    {
        var nomes = Enumerable.Range(1, 12)
            .Select(mes => FormatadorEmPortugues.DataPorExtenso(new DateOnly(2026, mes, 15)).Split(" de ")[1]);

        Assert.Equal(
            ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"],
            nomes);
    }

    [Fact]
    public void O_dia_vai_sem_zero_a_esquerda()
    {
        Assert.Equal("Domingo, 3 de janeiro", FormatadorEmPortugues.DataPorExtenso(new DateOnly(2027, 1, 3)));
        Assert.Equal("Quinta, 31 de dezembro", FormatadorEmPortugues.DataPorExtenso(new DateOnly(2026, 12, 31)));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("pt-BR")]
    [InlineData("")]
    public void O_texto_nao_muda_com_a_cultura_da_maquina(string cultura)
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultura);

            Assert.Equal("Terça, 1 de dezembro", FormatadorEmPortugues.DataPorExtenso(new DateOnly(2026, 12, 1)));
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }
}
