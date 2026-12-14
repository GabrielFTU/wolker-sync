namespace EliteFinanceiro.Api.Infra;

public sealed class AuthOptions
{
    public const string Secao = "Auth";

    public string? ChaveJwt { get; set; }
    public int HorasSessao { get; set; } = 8;
    public bool CookieSegura { get; set; }

    public byte[] ChaveBytes()
    {
        if (string.IsNullOrWhiteSpace(ChaveJwt))
            throw new InvalidOperationException("Chave das sessões não configurada (JWT_CHAVE). Gere com: openssl rand -base64 48");
        byte[] chave;
        try { chave = Convert.FromBase64String(ChaveJwt.Trim()); }
        catch (FormatException) { throw new InvalidOperationException("JWT_CHAVE não é base64 válido. Gere com: openssl rand -base64 48"); }
        if (chave.Length < 32)
            throw new InvalidOperationException("JWT_CHAVE precisa ter pelo menos 32 bytes. Gere com: openssl rand -base64 48");
        return chave;
    }
}

public sealed class AdminInicialOptions
{
    public const string Secao = "AdminInicial";

    public string? Email { get; set; }
    public string? Nome { get; set; }
    public string? Senha { get; set; }
}

public sealed class NexusOptions
{
    public const string Secao = "Nexus";

    public string BaseUrl { get; set; } = "https://napi.nexus.ind.br";
    public int TimeoutSegundos { get; set; } = 20;
}

public static class Fuso
{
    public static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
}
