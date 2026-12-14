using Dapper;
using Npgsql;

namespace EliteSync.Data;

public sealed record Empresa(short Id, string Cnpj, string Nome, bool Ativo, byte[]? TokenCifrado, string? TokenFinal,
    DateTime? TokenAtualizadoEm, DateTime? UltimoTesteEm, bool? UltimoTesteOk, string? UltimoTesteMensagem);

public sealed class EmpresaRepository(NpgsqlDataSource dataSource)
{
    private const string Colunas = """
        id AS "Id", cnpj AS "Cnpj", nome AS "Nome", ativo AS "Ativo", token_cifrado AS "TokenCifrado",
        token_final AS "TokenFinal", token_atualizado_em AS "TokenAtualizadoEm", ultimo_teste_em AS "UltimoTesteEm",
        ultimo_teste_ok AS "UltimoTesteOk", ultimo_teste_mensagem AS "UltimoTesteMensagem"
        """;

    public async Task<IReadOnlyList<Empresa>> ListarAsync(bool somenteAtivas, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var sql = $"SELECT {Colunas} FROM elite.empresa {(somenteAtivas ? "WHERE ativo" : "")} ORDER BY id";
        return (await conn.QueryAsync<Empresa>(new CommandDefinition(sql, cancellationToken: ct))).ToList();
    }

    public async Task<DateTime?> UltimaAlteracaoAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<DateTime?>(new CommandDefinition(
            "SELECT coalesce(max(atualizado_em), 'epoch') FROM elite.empresa", cancellationToken: ct));
    }

    public async Task<Empresa?> ObterPorCnpjAsync(string cnpj, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Empresa>(new CommandDefinition(
            $"SELECT {Colunas} FROM elite.empresa WHERE cnpj = @Cnpj", new { Cnpj = cnpj }, cancellationToken: ct));
    }

    public async Task<short> SalvarAsync(string cnpj, string nome, byte[] tokenCifrado, string tokenFinal,
        bool? testeOk, string? testeMensagem, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<short>(new CommandDefinition("""
            INSERT INTO elite.empresa (cnpj, nome, ativo, token_cifrado, token_final, token_atualizado_em,
                                       ultimo_teste_em, ultimo_teste_ok, ultimo_teste_mensagem, atualizado_em)
            VALUES (@Cnpj, @Nome, true, @TokenCifrado, @TokenFinal, now(),
                    CASE WHEN @TesteOk IS NULL THEN NULL ELSE now() END, @TesteOk, @TesteMensagem, now())
            ON CONFLICT (cnpj) DO UPDATE SET
                nome                  = EXCLUDED.nome,
                token_cifrado         = EXCLUDED.token_cifrado,
                token_final           = EXCLUDED.token_final,
                token_atualizado_em   = now(),
                ultimo_teste_em       = EXCLUDED.ultimo_teste_em,
                ultimo_teste_ok       = EXCLUDED.ultimo_teste_ok,
                ultimo_teste_mensagem = EXCLUDED.ultimo_teste_mensagem,
                atualizado_em         = now()
            RETURNING id
            """, new
        {
            Cnpj = cnpj,
            Nome = nome,
            TokenCifrado = tokenCifrado,
            TokenFinal = tokenFinal,
            TesteOk = testeOk,
            TesteMensagem = testeMensagem,
        }, cancellationToken: ct));
    }

    public async Task<bool> DefinirAtivoAsync(string cnpj, bool ativo, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE elite.empresa SET ativo = @Ativo, atualizado_em = now() WHERE cnpj = @Cnpj",
            new { Cnpj = cnpj, Ativo = ativo }, cancellationToken: ct)) > 0;
    }

    public async Task RegistrarTesteAsync(short id, bool ok, string mensagem, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE elite.empresa
               SET ultimo_teste_em = now(), ultimo_teste_ok = @Ok, ultimo_teste_mensagem = @Mensagem
             WHERE id = @Id
            """, new { Id = id, Ok = ok, Mensagem = mensagem.Length > 500 ? mensagem[..500] : mensagem }, cancellationToken: ct));
    }
}
