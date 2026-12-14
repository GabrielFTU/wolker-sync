namespace EliteFinanceiro.Shared;

public static class NexusUrl
{
    public const string ListaPagar = "v0/conta-pagar";
    public const string ListaReceber = "v0/contareceber";

    public static bool Segura(string? baseUrl) =>
        Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
        && string.IsNullOrEmpty(uri.UserInfo);
}
