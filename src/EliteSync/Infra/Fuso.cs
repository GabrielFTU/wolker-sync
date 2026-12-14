namespace EliteSync.Infra;

public static class Fuso
{
    public static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static DateTime Agora => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, SaoPaulo).DateTime;

    public static DateOnly Hoje => DateOnly.FromDateTime(Agora);

    public static DateOnly InicioDoMes(DateOnly d) => new(d.Year, d.Month, 1);

    public static DateOnly FimDoMes(DateOnly d) => InicioDoMes(d).AddMonths(1).AddDays(-1);

    public static IEnumerable<DateOnly> Meses(DateOnly inicio, DateOnly fim)
    {
        for (var m = InicioDoMes(inicio); m <= InicioDoMes(fim); m = m.AddMonths(1))
            yield return m;
    }

    public static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
