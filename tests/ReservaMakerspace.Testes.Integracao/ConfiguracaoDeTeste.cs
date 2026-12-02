using System.Security.Cryptography;

namespace ReservaMakerspace.Testes.Integracao;

/// <summary>Monta a configuração das fábricas de teste, com segredos gerados na hora.</summary>
public static class ConfiguracaoDeTeste
{
    /// <summary>Chave aleatória de 48 bytes (64 caracteres em base64), maior que o mínimo de 32.</summary>
    public static string NovaChave() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    /// <summary>
    /// O limite de tentativas dos testes de integração: os testes antigos fazem muitos logins seguidos e, no TestServer,
    /// todos têm o mesmo IP (nenhum). Os testes do próprio limite passam um valor baixo.
    /// </summary>
    public const int LimiteAlto = 100_000;

    public static Dictionary<string, string?> Para(
        string connectionString,
        string chave,
        string? coordenacaoEmail = null,
        string? coordenacaoSenha = null,
        bool aplicarMigracoes = true,
        bool aplicarDadosDeExemplo = false,
        string? senhaDeExemplo = null,
        bool modoDemonstracao = false,
        int limiteDeTentativas = LimiteAlto,
        int? janelaDoLimiteEmSegundos = null) => new()
    {
        ["ConnectionStrings:Makerspace"] = connectionString,
        ["Jwt:Chave"] = chave,
        ["CoordenacaoInicial:Email"] = coordenacaoEmail,
        ["CoordenacaoInicial:Senha"] = coordenacaoSenha,
        ["Banco:AplicarMigracoesNaSubida"] = aplicarMigracoes ? "true" : "false",
        // O WebApplicationFactory roda em Development e leria o appsettings.Development.json: desligada por padrão.
        ["DadosDeExemplo:Aplicar"] = aplicarDadosDeExemplo ? "true" : "false",
        ["DadosDeExemplo:Senha"] = senhaDeExemplo,
        // O modo demonstração apaga o banco na subida: só os testes de banco próprio o ligam.
        ["Demo:Ativa"] = modoDemonstracao ? "true" : "false",
        ["LimiteDeTentativas:PorMinuto"] = limiteDeTentativas.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["LimiteDeTentativas:JanelaEmSegundos"] = (janelaDoLimiteEmSegundos ?? 60).ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
