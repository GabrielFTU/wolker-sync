using Dapper;
using Npgsql;

namespace EliteSync.Data;

public sealed record MesCarga(string Endpoint, DateOnly Mes);

public sealed class SyncControleRepository(NpgsqlDataSource dataSource)
{
    private const long ChaveLock = 7_311_202_501;

    public async Task<BloqueioSync?> TentarBloquearAsync(CancellationToken ct)
    {
        var conn = await dataSource.OpenConnectionAsync(ct);
        try
        {
            var ok = await conn.ExecuteScalarAsync<bool>(new CommandDefinition(
                "SELECT pg_try_advisory_lock(@ChaveLock)", new { ChaveLock }, cancellationToken: ct));
            if (ok) return new BloqueioSync(conn, ChaveLock);
        }
        catch
        {
            await conn.DisposeAsync();
            throw;
        }
        await conn.DisposeAsync();
        return null;
    }

    public async Task<int> FecharExecucoesInterrompidasAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE elite.sync_execucao
               SET status = 'erro', fim = now(), erro = 'Interrompida: o worker parou antes de terminar'
             WHERE status = 'executando'
            """, cancellationToken: ct));
    }

    public async Task<bool> CargaInicialConcluidaAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(new CommandDefinition("""
            SELECT EXISTS (SELECT 1 FROM elite.sync_execucao WHERE tipo = 'carga_inicial' AND status = 'ok')
            """, cancellationToken: ct));
    }

    public async Task GarantirMesesAsync(IEnumerable<string> endpoints, IEnumerable<DateOnly> meses, CancellationToken ct)
    {
        var linhas = (from e in endpoints
                      from m in meses
                      select new { Endpoint = e, Mes = ConversaoData.ParaParametro(m) }).ToList();
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO elite.sync_carga (endpoint, mes, status, atualizado_em)
            VALUES (@Endpoint, @Mes::date, 'pendente', now())
            ON CONFLICT (endpoint, mes) DO NOTHING
            """, linhas, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<MesCarga>> ListarMesesNaoConcluidosAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var linhas = await conn.QueryAsync<(string Endpoint, DateTime Mes)>(new CommandDefinition("""
            SELECT endpoint, mes FROM elite.sync_carga WHERE status <> 'ok' ORDER BY mes, endpoint
            """, cancellationToken: ct));
        return linhas.Select(l => new MesCarga(l.Endpoint, DateOnly.FromDateTime(l.Mes))).ToList();
    }

    public async Task MarcarMesAsync(string endpoint, DateOnly mes, long? totalApi, int totalGravado, bool ok, string? erro, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO elite.sync_carga (endpoint, mes, total_api, total_gravado, status, erro, atualizado_em)
            VALUES (@Endpoint, @Mes::date, @TotalApi, @TotalGravado, @Status, @Erro, now())
            ON CONFLICT (endpoint, mes) DO UPDATE SET
                total_api     = EXCLUDED.total_api,
                total_gravado = EXCLUDED.total_gravado,
                status        = EXCLUDED.status,
                erro          = EXCLUDED.erro,
                atualizado_em = now()
            """, new
        {
            Endpoint = endpoint,
            Mes = ConversaoData.ParaParametro(mes),
            TotalApi = totalApi is null ? (int?)null : (int)Math.Min(totalApi.Value, int.MaxValue),
            TotalGravado = totalGravado,
            Status = ok ? "ok" : "erro",
            Erro = erro,
        }, cancellationToken: ct));
    }

    public async Task<int> IniciarExecucaoAsync(string tipo, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            INSERT INTO elite.sync_execucao (tipo, inicio, status) VALUES (@Tipo, now(), 'executando') RETURNING id
            """, new { Tipo = tipo }, cancellationToken: ct));
    }

    public async Task FinalizarExecucaoAsync(int id, string status, int requisicoes, int inseridos, int atualizados, string? erro)
    {
        await using var conn = await dataSource.OpenConnectionAsync(CancellationToken.None);
        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE elite.sync_execucao
               SET fim = now(), status = @Status, requisicoes = @Requisicoes,
                   inseridos = @Inseridos, atualizados = @Atualizados, erro = @Erro
             WHERE id = @Id
            """, new
        {
            Id = id,
            Status = status,
            Requisicoes = requisicoes,
            Inseridos = inseridos,
            Atualizados = atualizados,
            Erro = erro is { Length: > 4000 } ? erro[..4000] : erro,
        }));
    }
}

public sealed class BloqueioSync(NpgsqlConnection conexao, long chave) : IAsyncDisposable
{
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (conexao.State == System.Data.ConnectionState.Open)
                await conexao.ExecuteAsync("SELECT pg_advisory_unlock(@chave)", new { chave });
        }
        catch
        {
        }
        await conexao.DisposeAsync();
    }
}
