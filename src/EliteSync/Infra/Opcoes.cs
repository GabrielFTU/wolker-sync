namespace EliteSync.Infra;

public sealed class NexusOptions
{
    public const string Secao = "Nexus";

    public string BaseUrl { get; set; } = "https://napi.nexus.ind.br";
    public int IntervaloEntreRequisicoesMs { get; set; } = 700;
    public int TimeoutSegundos { get; set; } = 60;
    public int TamanhoPagina { get; set; } = 100;
}

public sealed class SyncOptions
{
    public const string Secao = "Sync";

    public DateOnly DataInicioCarga { get; set; } = new(2025, 12, 1);
    public int IntervaloIncrementalMinutos { get; set; } = 60;
    public int MargemDias { get; set; } = 2;
    public DayOfWeek DiaCargaCompleta { get; set; } = DayOfWeek.Sunday;
    public TimeOnly HoraCargaCompleta { get; set; } = new(3, 0);
    public bool ModoTeste { get; set; }
    public string? ModoTesteCnpj { get; set; }

    public string[] StatusAbertoPagar { get; set; } = [];
    public string[] StatusAbertoReceber { get; set; } = [];
}
