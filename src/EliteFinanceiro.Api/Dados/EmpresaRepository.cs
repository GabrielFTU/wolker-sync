using Dapper;
using Npgsql;

namespace EliteFinanceiro.Api.Dados;

public sealed class EmpresaLinha
{
    public short Id { get; init; }
    public string Cnpj { get; init; } = "";
    public string Nome { get; init; } = "";
    public bool Ativo { get; init; }
    public string? TokenFinal { get; init; }
    public DateTime? TokenAtualizadoEm { get; init; }
    public DateTime? UltimoTesteEm { get; init; }
    public bool? UltimoTesteOk { get; init; }
    public string? UltimoTesteMensagem { get; init; }
    public string? SyncTipo { get; init; }
    public string? SyncStatus { get; init; }
    public DateTime? SyncInicio { get; init; }
    public DateTime? SyncFim { get; init; }
    public string? SyncErro { get; init; }
    public int MesesOk { get; init; }
    public int MesesErro { get; init; }
    public int MesesTotal { get; init; }
}

public sealed record EmpresaCifrada(short Id, string Cnpj, byte[]? TokenCifrado);

public sealed class EmpresaRepository(NpgsqlDataSource dataSource)
{
    private const string SqlLista = """
        SELECT e.id                    AS "Id",
               e.cnpj                  AS "Cnpj",
               e.nome                  AS "Nome",
               e.ativo                 AS "Ativo",
               e.token_final           AS "TokenFinal",
               e.token_atualizado_em   AS "TokenAtualizadoEm",
               e.ultimo_teste_em       AS "UltimoTesteEm",
               e.ultimo_teste_ok       AS "UltimoTesteOk",
               e.ultimo_teste_mensagem AS "UltimoTesteMensagem",
               x.tipo                  AS "SyncTipo",
               x.status                AS "SyncStatus",
               x.inicio                AS "SyncInicio",
               x.fim                   AS "SyncFim",
               left(x.erro, 300)       AS "SyncErro",
               coalesce(c.meses_ok, 0)    AS "MesesOk",
               coalesce(c.meses_erro, 0)  AS "MesesErro",
               coalesce(c.meses_total, 0) AS "MesesTotal"
          FROM elite.empresa e
          LEFT JOIN LATERAL (
                SELECT s.tipo, s.status, s.inicio, s.fim, s.erro
                  FROM elite.sync_execucao s
                 WHERE s.empresa_id = e.id
                 ORDER BY s.inicio DESC
                 LIMIT 1) x ON true
          LEFT JOIN LATERAL (
                SELECT count(*) FILTER (WHERE sc.status = 'ok')::int   AS meses_ok,
                       count(*) FILTER (WHERE sc.status = 'erro')::int AS meses_erro,
                       count(*)::int                                   AS meses_total
                  FROM elite.sync_carga sc
                 WHERE sc.empresa_id = e.id) c ON true
        """;

    public async Task<IReadOnlyList<EmpresaLinha>> ListarAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<EmpresaLinha>(new CommandDefinition(
            SqlLista + " ORDER BY e.nome, e.id", cancellationToken: ct))).ToList();
    }

    public async Task<EmpresaLinha?> ObterAsync(short id, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<EmpresaLinha>(new CommandDefinition(
            SqlLista + " WHERE e.id = @Id", new { Id = id }, cancellationToken: ct));
    }

    public async Task<EmpresaCifrada?> ObterCifradaAsync(short id, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<EmpresaCifrada>(new CommandDefinition(
            """SELECT id AS "Id", cnpj AS "Cnpj", token_cifrado AS "TokenCifrado" FROM elite.empresa WHERE id = @Id""",
            new { Id = id }, cancellationToken: ct));
    }

    public async Task<bool> CnpjExisteAsync(string cnpj, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
            "SELECT EXISTS (SELECT 1 FROM elite.empresa WHERE cnpj = @Cnpj)", new { Cnpj = cnpj }, cancellationToken: ct));
    }

    public async Task<short?> InserirAsync(string cnpj, string nome, byte[] tokenCifrado, string tokenFinal,
        string testeMensagem, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<short?>(new CommandDefinition("""
            INSERT INTO elite.empresa (cnpj, nome, ativo, token_cifrado, token_final, token_atualizado_em,
                                       ultimo_teste_em, ultimo_teste_ok, ultimo_teste_mensagem, atualizado_em)
            VALUES (@Cnpj, @Nome, true, @TokenCifrado, @TokenFinal, now(), now(), true, @Mensagem, now())
            ON CONFLICT (cnpj) DO NOTHING
            RETURNING id
            """, new { Cnpj = cnpj, Nome = nome, TokenCifrado = tokenCifrado, TokenFinal = tokenFinal, Mensagem = testeMensagem },
            cancellationToken: ct));
    }

    public async Task<bool> AtualizarNomeAsync(short id, string nome, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE elite.empresa SET nome = @Nome, atualizado_em = now() WHERE id = @Id",
            new { Id = id, Nome = nome }, cancellationToken: ct)) > 0;
    }

    public async Task<bool> AtualizarTokenAsync(short id, string nome, byte[] tokenCifrado, string tokenFinal,
        string testeMensagem, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE elite.empresa
               SET nome = @Nome,
                   token_cifrado = @TokenCifrado,
                   token_final = @TokenFinal,
                   token_atualizado_em = now(),
                   ultimo_teste_em = now(),
                   ultimo_teste_ok = true,
                   ultimo_teste_mensagem = @Mensagem,
                   atualizado_em = now()
             WHERE id = @Id
            """, new { Id = id, Nome = nome, TokenCifrado = tokenCifrado, TokenFinal = tokenFinal, Mensagem = testeMensagem },
            cancellationToken: ct)) > 0;
    }

    public async Task<bool> DefinirAtivoAsync(short id, bool ativo, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE elite.empresa SET ativo = @Ativo, atualizado_em = now() WHERE id = @Id",
            new { Id = id, Ativo = ativo }, cancellationToken: ct)) > 0;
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
