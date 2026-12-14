using Dapper;
using Npgsql;

namespace EliteFinanceiro.Api.Dados;

public sealed record Usuario(int Id, string Nome, string Email, string SenhaHash, string Perfil, bool Ativo);

public sealed class UsuarioRepository(NpgsqlDataSource dataSource)
{
    private const string Colunas = """
        id AS "Id", nome AS "Nome", email AS "Email", senha_hash AS "SenhaHash", perfil AS "Perfil", ativo AS "Ativo"
        """;

    public async Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Usuario>(new CommandDefinition(
            $"SELECT {Colunas} FROM elite.usuario WHERE email = @Email", new { Email = email }, cancellationToken: ct));
    }

    public async Task<Usuario?> ObterPorIdAsync(int id, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Usuario>(new CommandDefinition(
            $"SELECT {Colunas} FROM elite.usuario WHERE id = @Id", new { Id = id }, cancellationToken: ct));
    }

    public async Task<bool> ExisteAlgumAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM elite.usuario)", cancellationToken: ct));
    }

    public async Task CriarAsync(string nome, string email, string senhaHash, string perfil, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO elite.usuario (nome, email, senha_hash, perfil, ativo)
            VALUES (@Nome, @Email, @SenhaHash, @Perfil, true)
            """, new { Nome = nome, Email = email, SenhaHash = senhaHash, Perfil = perfil }, cancellationToken: ct));
    }

    public async Task AlterarSenhaAsync(int id, string senhaHash, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE elite.usuario SET senha_hash = @SenhaHash WHERE id = @Id",
            new { Id = id, SenhaHash = senhaHash }, cancellationToken: ct));
    }
}
