using EliteFinanceiro.Api.Dados;
using EliteFinanceiro.Api.Infra;
using Microsoft.Extensions.Options;

namespace EliteFinanceiro.Api.Seguranca;

public sealed class InicializadorAdmin(UsuarioRepository usuarios, IOptions<AdminInicialOptions> opcoes, ILogger<InicializadorAdmin> log)
{
    public async Task ExecutarAsync(CancellationToken ct)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            try
            {
                await CriarSeNecessarioAsync(ct);
                return;
            }
            catch (Npgsql.NpgsqlException ex) when (tentativa < 10)
            {
                log.LogWarning("Banco indisponível ({Erro}). Tentando de novo em 3 s.", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }
    }

    private async Task CriarSeNecessarioAsync(CancellationToken ct)
    {
        if (await usuarios.ExisteAlgumAsync(ct)) return;

        var o = opcoes.Value;
        var email = (o.Email ?? "").Trim().ToLowerInvariant();
        if (email.Length == 0 || !email.Contains('@') || string.IsNullOrEmpty(o.Senha))
        {
            log.LogWarning("Nenhum usuário cadastrado. Preencha ADMIN_EMAIL e ADMIN_SENHA_INICIAL no .env e reinicie a API para criar o administrador.");
            return;
        }
        if (Senhas.ProblemaNaNovaSenha(o.Senha) is { } problema)
        {
            log.LogError("ADMIN_SENHA_INICIAL recusada: {Problema}", problema);
            return;
        }

        var nome = string.IsNullOrWhiteSpace(o.Nome) ? "Administrador" : o.Nome.Trim();
        await usuarios.CriarAsync(nome, email, Senhas.Gerar(o.Senha), "admin", ct);
        log.LogWarning("Usuário administrador criado. Entre no sistema, troque a senha em 'Minha senha' e apague ADMIN_SENHA_INICIAL do .env.");
    }
}
