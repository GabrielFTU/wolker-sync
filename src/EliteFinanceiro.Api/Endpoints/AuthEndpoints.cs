using System.Security.Claims;
using EliteFinanceiro.Api.Dados;
using EliteFinanceiro.Api.Infra;
using EliteFinanceiro.Api.Seguranca;

namespace EliteFinanceiro.Api.Endpoints;

public static class AuthEndpoints
{
    public sealed record LoginRequisicao(string? Email, string? Senha);
    public sealed record SenhaRequisicao(string? SenhaAtual, string? NovaSenha);
    public sealed record UsuarioDto(int Id, string Nome, string Email, string Perfil);

    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/auth");
        g.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting(Limites.Login);
        g.MapPost("/logout", (HttpResponse r, ServicoSessao s) => { s.Encerrar(r); return Results.NoContent(); }).AllowAnonymous();
        g.MapGet("/sessao", (ClaimsPrincipal u) => Results.Ok(new
        {
            usuario = u.Identity?.IsAuthenticated == true ? new UsuarioDto(u.Id(), u.Nome(), u.Email(), u.Perfil()) : null,
        })).AllowAnonymous();
        g.MapPost("/senha", AlterarSenhaAsync).RequireAuthorization().RequireRateLimiting(Limites.Login);
    }

    private static async Task<IResult> LoginAsync(LoginRequisicao req, UsuarioRepository usuarios, ServicoSessao sessoes,
        HttpContext http, ILoggerFactory logs, CancellationToken ct)
    {
        var email = (req.Email ?? "").Trim().ToLowerInvariant();
        var usuario = email.Length is > 0 and <= 254 ? await usuarios.ObterPorEmailAsync(email, ct) : null;
        var senhaOk = Senhas.Conferir(req.Senha is { Length: <= Senhas.TamanhoMaximo } s ? s : "", usuario?.SenhaHash);

        if (usuario is null || !senhaOk || !usuario.Ativo)
        {
            logs.CreateLogger("Login").LogWarning("Login recusado (origem {Ip})", http.Connection.RemoteIpAddress);
            return Respostas.Erro(StatusCodes.Status401Unauthorized, "E-mail ou senha inválidos.");
        }

        sessoes.Iniciar(http.Response, usuario);
        logs.CreateLogger("Login").LogInformation("Login do usuário {Id} (origem {Ip})", usuario.Id, http.Connection.RemoteIpAddress);
        return Results.Ok(new UsuarioDto(usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil));
    }

    private static async Task<IResult> AlterarSenhaAsync(SenhaRequisicao req, ClaimsPrincipal eu, UsuarioRepository usuarios,
        ServicoSessao sessoes, HttpContext http, ILoggerFactory logs, CancellationToken ct)
    {
        var usuario = await usuarios.ObterPorIdAsync(eu.Id(), ct);
        if (usuario is null || !usuario.Ativo) return Respostas.Erro(StatusCodes.Status401Unauthorized, "Sessão expirada.");

        if (!Senhas.Conferir(req.SenhaAtual is { Length: <= Senhas.TamanhoMaximo } s ? s : "", usuario.SenhaHash))
            return Respostas.Erro(StatusCodes.Status400BadRequest, "A senha atual não confere.");

        if (Senhas.ProblemaNaNovaSenha(req.NovaSenha) is { } problema)
            return Respostas.Erro(StatusCodes.Status400BadRequest, problema);
        if (req.NovaSenha == req.SenhaAtual)
            return Respostas.Erro(StatusCodes.Status400BadRequest, "A nova senha precisa ser diferente da atual.");

        var hash = Senhas.Gerar(req.NovaSenha!);
        await usuarios.AlterarSenhaAsync(usuario.Id, hash, ct);
        sessoes.Esquecer(usuario.Id);
        sessoes.Iniciar(http.Response, usuario with { SenhaHash = hash });
        logs.CreateLogger("Login").LogInformation("Usuário {Id} alterou a própria senha", usuario.Id);
        return Results.NoContent();
    }
}
