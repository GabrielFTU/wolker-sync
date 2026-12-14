using System.Text.Json;
using static EliteSync.Api.Models.LeituraJson;

namespace EliteSync.Api.Models;

public sealed record ContaPagarNexus(
    string Uuid,
    string? PessoaUuid,
    string? PessoaNome,
    string? Descricao,
    string? NumeroDocumento,
    int? Parcela,
    int? QuantidadeParcela,
    string? ParcelaDescricao,
    string? FormaPagamentoUuid,
    string? FormaPagamentoNome,
    string? Tipo,
    string? StatusParcela,
    DateOnly? DataEmissao,
    DateOnly? DataVencimento,
    DateOnly? DataCompetencia,
    decimal? Valor,
    decimal? Saldo,
    string? Conferido,
    string? Previsao,
    IReadOnlyList<ApropriacaoNexus> Apropriacoes,
    IReadOnlyList<BaixaNexus> Baixas,
    string Raw)
{
    public static ContaPagarNexus DeJson(JsonElement el)
    {
        var uuid = Texto(el, "uuid");
        if (string.IsNullOrWhiteSpace(uuid))
            throw new FormatException("conta a pagar sem 'uuid'");

        var pessoa = Prop(el, "pessoa");
        var forma = Prop(el, "formaPagamento");

        return new ContaPagarNexus(
            Uuid: uuid,
            PessoaUuid: pessoa is { } p ? Texto(p, "uuid") : null,
            PessoaNome: pessoa is { } p2 ? Texto(p2, "descritivo") : null,
            Descricao: Texto(el, "descricao"),
            NumeroDocumento: Texto(el, "numeroDocumento"),
            Parcela: Int(el, "parcela"),
            QuantidadeParcela: Int(el, "quantidadeParcela"),
            ParcelaDescricao: Texto(el, "parcelaDescricao"),
            FormaPagamentoUuid: forma is { } f ? Texto(f, "uuid") : null,
            FormaPagamentoNome: forma is { } f2 ? Texto(f2, "descritivo") : null,
            Tipo: Texto(el, "tipo"),
            StatusParcela: Texto(el, "statusParcela"),
            DataEmissao: DataNegocio(el, "dataEmissao"),
            DataVencimento: DataNegocio(el, "dataVencimento"),
            DataCompetencia: DataNegocio(el, "dataCompetencia"),
            Valor: LeituraJson.Valor(el, "valor"),
            Saldo: LeituraJson.Valor(el, "saldo"),
            Conferido: SimNao(el, "conferido"),
            Previsao: SimNao(el, "previsao"),
            Apropriacoes: Lista(el, "apropriacoes").Select(ApropriacaoNexus.DeJson).ToList(),
            Baixas: BaixaNexus.DeLista(Lista(el, "baixas")),
            Raw: el.GetRawText());
    }
}

public sealed record ApropriacaoNexus(string? ContaUuid, string? ContaDescricao, decimal? Valor, IReadOnlyList<CentroCustoNexus> CentrosDeCusto)
{
    public static ApropriacaoNexus DeJson(JsonElement el) => new(
        Texto(el, "uuid"),
        Texto(el, "descritivo"),
        LeituraJson.Valor(el, "valor"),
        Lista(el, "centrosDeCusto").Select(CentroCustoNexus.DeJson).ToList());
}

public sealed record CentroCustoNexus(string? Uuid, string? Descricao, decimal? Valor)
{
    public static CentroCustoNexus DeJson(JsonElement el) => new(Texto(el, "uuid"), Texto(el, "descritivo"), LeituraJson.Valor(el, "valor"));
}

public sealed record BaixaNexus(
    int Sequencia, string? Uuid, DateOnly? Data, decimal? Valor,
    decimal? Multa, decimal? Juros, decimal? Desconto, decimal? Total, string Raw)
{
    public static IReadOnlyList<BaixaNexus> DeLista(IEnumerable<JsonElement> itens) =>
        itens.Select((el, i) => new BaixaNexus(
            Sequencia: i + 1,
            Uuid: Texto(el, "uuid"),
            Data: LeituraJson.DataNegocio(el, "data"),
            Valor: LeituraJson.Valor(el, "valor"),
            Multa: LeituraJson.Valor(el, "multa"),
            Juros: LeituraJson.Valor(el, "juros"),
            Desconto: LeituraJson.Valor(el, "desconto"),
            Total: LeituraJson.Valor(el, "total"),
            Raw: el.GetRawText())).ToList();
}
