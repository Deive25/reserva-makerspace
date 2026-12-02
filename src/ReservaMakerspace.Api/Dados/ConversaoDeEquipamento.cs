using ReservaMakerspace.Contratos.Equipamentos;
using ReservaMakerspace.Dominio;

namespace ReservaMakerspace.Api.Dados;

/// <summary>
/// Entre a máquina do domínio e os contratos. A resposta é montada em memória, depois da consulta: a janela é um objeto
/// do domínio (e não colunas soltas), e o EF Core não a traduz dentro de um <c>Select</c> para o SQL.
/// </summary>
public static class ConversaoDeEquipamento
{
    /// <summary>A resposta da máquina; o tipo precisa estar carregado.</summary>
    public static EquipamentoResposta Resposta(this Equipamento e) =>
        new(e.Id, e.Nome, e.TipoId, e.Tipo.Nome, e.Ativo, e.PapelMinimo,
            e.Janela is { } j ? new JanelaResposta(j.Dias, j.AbreAs, j.FechaAs) : null);

    /// <summary>
    /// A janela do pedido, já validada (os campos existem, os dias não se repetem e abrir é antes de fechar).
    /// Sem janela no pedido, a máquina fica disponível 24 h.
    /// </summary>
    public static JanelaDeDisponibilidade? ParaOADominio(this PedidoDeJanela? pedido) =>
        pedido is null ? null : new JanelaDeDisponibilidade(pedido.Dias!, pedido.AbreAs!.Value, pedido.FechaAs!.Value);
}
