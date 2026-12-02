namespace ReservaMakerspace.Api.Demonstracao;

/// <summary>
/// A chave <c>Demo:Ativa</c> (falsa por padrão; só o Render a liga). Uma chave só governa as quatro peças do modo
/// demonstração (redefinição do banco, pessoas sem senha, <c>POST /auth/demo</c> e trava do papel), para que nunca
/// fiquem ligadas pela metade (plano do 1.11, decisão 2).
/// </summary>
public sealed record ModoDemonstracao(bool Ativo)
{
    public static ModoDemonstracao Ler(IConfiguration configuracao) => new(configuracao.GetValue("Demo:Ativa", false));
}
