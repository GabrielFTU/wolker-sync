using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using EliteFinanceiro.Api.Dados;
using EliteFinanceiro.Api.Infra;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EliteFinanceiro.Api.Seguranca;

public sealed class ServicoSessao(AuthOptions opcoes, UsuarioRepository usuarios, IMemoryCache cache)
{
    public const string NomeCookie = "elite_sessao";
    public const string CaminhoCookie = "/api";
    public const string Emissor = "elite-financeiro";
    public const string Audiencia = "elite-financeiro-web";
    public const string ClaimPerfil = "perfil";
    public const string ClaimCarimbo = "carimbo";

    private static readonly TimeSpan ValidadeCache = TimeSpan.FromSeconds(30);

    private readonly SymmetricSecurityKey _chave = new(opcoes.ChaveBytes());

    public SymmetricSecurityKey Chave => _chave;

    public void Iniciar(HttpResponse resposta, Usuario usuario)
    {
        var agora = DateTime.UtcNow;
        var expira = agora.AddHours(Math.Clamp(opcoes.HorasSessao, 1, 24));
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emissor,
            Audience = Audiencia,
            IssuedAt = agora,
            NotBefore = agora,
            Expires = expira,
            SigningCredentials = new SigningCredentials(_chave, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = usuario.Id.ToString(),
                [JwtRegisteredClaimNames.Name] = usuario.Nome,
                [JwtRegisteredClaimNames.Email] = usuario.Email,
                [ClaimPerfil] = usuario.Perfil,
                [ClaimCarimbo] = Carimbo(usuario),
            },
        });

        resposta.Cookies.Append(NomeCookie, token, OpcoesCookie(expira));
    }

    public void Encerrar(HttpResponse resposta) =>
        resposta.Cookies.Delete(NomeCookie, OpcoesCookie(null));

    public async Task<bool> SessaoValidaAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        if (!int.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)) return false;
        var carimbo = principal.FindFirstValue(ClaimCarimbo);
        if (string.IsNullOrEmpty(carimbo)) return false;

        var atual = await cache.GetOrCreateAsync(ChaveCache(id), async entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = ValidadeCache;
            var usuario = await usuarios.ObterPorIdAsync(id, ct);
            return usuario is { Ativo: true } ? Carimbo(usuario) : "";
        });
        return !string.IsNullOrEmpty(atual) && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(atual), Encoding.ASCII.GetBytes(carimbo));
    }

    public void Esquecer(int id) => cache.Remove(ChaveCache(id));

    private static string ChaveCache(int id) => "sessao:" + id;

    private static string Carimbo(Usuario u) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{u.SenhaHash}|{u.Perfil}|{u.Ativo}|{u.Email}")))[..24];

    private CookieOptions OpcoesCookie(DateTime? expira) => new()
    {
        HttpOnly = true,
        Secure = opcoes.CookieSegura,
        SameSite = SameSiteMode.Strict,
        Path = CaminhoCookie,
        Expires = expira,
        IsEssential = true,
    };
}

public static class UsuarioLogado
{
    public static int Id(this ClaimsPrincipal p) => int.Parse(p.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
    public static string Nome(this ClaimsPrincipal p) => p.FindFirstValue(JwtRegisteredClaimNames.Name) ?? "";
    public static string Email(this ClaimsPrincipal p) => p.FindFirstValue(JwtRegisteredClaimNames.Email) ?? "";
    public static string Perfil(this ClaimsPrincipal p) => p.FindFirstValue(ServicoSessao.ClaimPerfil) ?? "";
}
