using System.Text.Json;

namespace EliteSync.Api.Models;

public sealed record PaginaNexus(long Total, long Quantidade, bool HasMore, IReadOnlyList<JsonElement> Itens)
{
    public static PaginaNexus DeJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement.Clone();

        var itens = LeituraJson.Prop(raiz, "values") is { ValueKind: JsonValueKind.Array } values
            ? values.EnumerateArray().ToList()
            : throw new FormatException("resposta paginada sem 'values'");

        return new PaginaNexus(
            Total: LeituraJson.Long(raiz, "total") ?? itens.Count,
            Quantidade: LeituraJson.Long(raiz, "quantity") ?? itens.Count,
            HasMore: LeituraJson.Prop(raiz, "hasMore") is { ValueKind: JsonValueKind.True },
            Itens: itens);
    }
}

public sealed class NexusApiException(int status, string mensagem, string url)
    : Exception($"Nexus respondeu HTTP {status} em {url}: {mensagem}")
{
    public int Status { get; } = status;
    public string Url { get; } = url;

    public bool ErroDeAutenticacao => Status is 401 or 403;

    public static string LerMensagem(string? corpo)
    {
        if (string.IsNullOrWhiteSpace(corpo)) return "(sem corpo)";
        try
        {
            using var doc = JsonDocument.Parse(corpo);
            var r = doc.RootElement;
            if (LeituraJson.Prop(r, "title") is not null || LeituraJson.Prop(r, "detail") is not null)
            {
                return $"{LeituraJson.Texto(r, "title")}: {LeituraJson.Texto(r, "detail")} " +
                       $"(code={LeituraJson.Texto(r, "code")}, userMessage={LeituraJson.Texto(r, "userMessage")}, " +
                       $"correlationId={LeituraJson.Texto(r, "correlationId")})";
            }
            if (LeituraJson.Prop(r, "description") is not null)
                return $"{LeituraJson.Texto(r, "code")}: {LeituraJson.Texto(r, "description")}";
        }
        catch (JsonException)
        {
        }
        return corpo.Length > 500 ? corpo[..500] + "..." : corpo;
    }
}
