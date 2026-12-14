using System.Text.Json;
using static EliteSync.Api.Models.LeituraJson;

namespace EliteSync.Api.Models;

public sealed record ContaReceberNexus(
    string ContaUuid,
    long? IdNexus,
    string? PessoaUuid,
    string? PessoaNome,
    string? DescricaoCobranca,
    string? NumeroDocumento,
    int? Parcela,
    int? QuantidadeParcela,
    string? ParcelaDescricao,
    string? FormaPagamentoUuid,
    string? FormaPagamentoNome,
    string? IdImpressao,
    string? Tipo,
    string? StatusParcela,
    DateOnly? DataEmissao,
    DateOnly? DataVencimento,
    decimal? Valor,
    decimal? Saldo,
    IReadOnlyList<BaixaNexus> Baixas,
    string Raw)
{
    public static ContaReceberNexus DeJson(JsonElement el)
    {
        var uuid = Texto(el, "contaUuid");
        if (string.IsNullOrWhiteSpace(uuid))
            throw new FormatException("conta a receber sem 'contaUuid'");

        return new ContaReceberNexus(
            ContaUuid: uuid,
            IdNexus: Long(el, "id"),
            PessoaUuid: Texto(el, "pessoaUuid"),
            PessoaNome: Texto(el, "pessoaNome"),
            DescricaoCobranca: Texto(el, "descricaoCobranca"),
            NumeroDocumento: Texto(el, "numeroDocumento"),
            Parcela: Int(el, "parcela"),
            QuantidadeParcela: Int(el, "quantidadeParcela"),
            ParcelaDescricao: Texto(el, "parcelaDescricao"),
            FormaPagamentoUuid: Texto(el, "formaPagamentoUuid"),
            FormaPagamentoNome: Texto(el, "formaNome"),
            IdImpressao: Texto(el, "idImpressao"),
            Tipo: Texto(el, "tipo"),
            StatusParcela: Texto(el, "statusParcela"),
            DataEmissao: DataNegocio(el, "dataEmissao"),
            DataVencimento: DataNegocio(el, "dataVencimento"),
            Valor: LeituraJson.Valor(el, "valor"),
            Saldo: LeituraJson.Valor(el, "saldo"),
            Baixas: BaixaNexus.DeLista(Lista(el, "baixas")),
            Raw: el.GetRawText());
    }
}
