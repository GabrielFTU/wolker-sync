namespace EliteSync.Data;

public readonly record struct ResultadoGravacao(int Inseridos, int Atualizados, int Inalterados)
{
    public int Total => Inseridos + Atualizados + Inalterados;
}

public sealed record ContagemTipoStatus(string Campo, string? ValorApi, string Normalizado, long Quantidade);

internal static class ConversaoData
{
    public static DateTime? ParaParametro(DateOnly? d) => d?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
}
