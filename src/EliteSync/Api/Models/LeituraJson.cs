using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using EliteSync.Infra;

namespace EliteSync.Api.Models;

internal static class LeituraJson
{
    private static readonly JsonSerializerOptions Indentado = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static JsonElement? Prop(JsonElement el, string nome)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        if (!el.TryGetProperty(nome, out var v)) return null;
        return v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : v;
    }

    public static string? Texto(JsonElement el, string nome) => Prop(el, nome) switch
    {
        { ValueKind: JsonValueKind.String } v => v.GetString(),
        { ValueKind: JsonValueKind.Number } v => v.GetRawText(),
        { ValueKind: JsonValueKind.True } => "true",
        { ValueKind: JsonValueKind.False } => "false",
        _ => null,
    };

    public static decimal? Numero(JsonElement el, string nome) => Prop(el, nome) switch
    {
        { ValueKind: JsonValueKind.Number } v when v.TryGetDecimal(out var d) => d,
        { ValueKind: JsonValueKind.String } v when decimal.TryParse(v.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) => d,
        _ => null,
    };

    private const decimal LimiteMonetario = 9_999_999_999_999.99m;

    public static decimal? Valor(JsonElement el, string nome)
    {
        var d = Numero(el, nome);
        if (d is { } v && Math.Abs(v) > LimiteMonetario)
            throw new FormatException($"'{nome}' fora do limite de numeric(15,2): {v}");
        return d;
    }

    public static long? Long(JsonElement el, string nome)
    {
        var d = Numero(el, nome);
        return d is null || d > long.MaxValue || d < long.MinValue ? null : (long)decimal.Truncate(d.Value);
    }

    public static int? Int(JsonElement el, string nome)
    {
        var d = Numero(el, nome);
        return d is null || d > int.MaxValue || d < int.MinValue ? null : (int)decimal.Truncate(d.Value);
    }

    public static string? SimNao(JsonElement el, string nome) => Prop(el, nome) switch
    {
        { ValueKind: JsonValueKind.True } => "S",
        { ValueKind: JsonValueKind.False } => "N",
        { ValueKind: JsonValueKind.String } v when v.GetString() is { Length: 1 } s => s.ToUpperInvariant(),
        _ => null,
    };

    public static DateOnly? DataNegocio(JsonElement el, string nome) => Prop(el, nome) switch
    {
        { ValueKind: JsonValueKind.String } v => ConverterData(v.GetString()),
        { ValueKind: JsonValueKind.Number } v when v.TryGetInt64(out var ms) =>
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(ms), Fuso.SaoPaulo).DateTime),
        _ => null,
    };

    public static DateOnly? ConverterData(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim();
        var colchete = s.IndexOf('[');
        if (colchete > 0) s = s[..colchete];

        if (s.Length == 10 && DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;

        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt) && dt.Kind == DateTimeKind.Unspecified)
            return DateOnly.FromDateTime(dt);

        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dto))
        {
            if (dto.TimeOfDay == TimeSpan.Zero) return DateOnly.FromDateTime(dto.DateTime);
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(dto, Fuso.SaoPaulo).DateTime);
        }

        return null;
    }

    public static IEnumerable<JsonElement> Lista(JsonElement el, string nome) =>
        Prop(el, nome) is { ValueKind: JsonValueKind.Array } arr ? arr.EnumerateArray() : [];

    public static string Indentar(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return JsonSerializer.Serialize(doc.RootElement, Indentado);
    }
}
