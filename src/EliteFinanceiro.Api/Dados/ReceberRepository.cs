using System.Text;
using Dapper;
using Npgsql;

namespace EliteFinanceiro.Api.Dados;

public enum SituacaoReceber { Aberto, Vencido, AVencer, Baixado, Todos }

public sealed record FiltroTitulosReceber(short? EmpresaId, string? Forma, SituacaoReceber Situacao, string? Busca,
    DateTime? VencimentoDe, DateTime? VencimentoAte, int Pagina, int Tamanho);

public sealed class TotaisReceber
{
    public string Hoje { get; init; } = "";
    public decimal TotalAberto { get; init; }
    public int QtdAberto { get; init; }
    public decimal Vencido { get; init; }
    public int QtdVencido { get; init; }
    public decimal AVencer { get; init; }
    public int QtdAVencer { get; init; }
    public decimal Proximos7Dias { get; init; }
    public int QtdProximos7Dias { get; init; }
}

public sealed class FaixaAtraso
{
    public string Faixa { get; init; } = "";
    public decimal Saldo { get; init; }
    public int Quantidade { get; init; }
}

public sealed class ClienteDevedor
{
    public string Nome { get; init; } = "";
    public int Quantidade { get; init; }
    public decimal Aberto { get; init; }
    public decimal Vencido { get; init; }
    public int? MaiorAtraso { get; init; }
}

public sealed class TituloReceber
{
    public long Id { get; init; }
    public short EmpresaId { get; init; }
    public string EmpresaNome { get; init; } = "";
    public string? Cliente { get; init; }
    public string? Documento { get; init; }
    public string? Parcela { get; init; }
    public string? FormaPagamento { get; init; }
    public string? Tipo { get; init; }
    public string? Status { get; init; }
    public string? Emissao { get; init; }
    public string? Vencimento { get; init; }
    public decimal? Valor { get; init; }
    public decimal Saldo { get; init; }
    public int? DiasAtraso { get; init; }
}

public sealed class SomaTitulos
{
    public int Total { get; init; }
    public decimal Valor { get; init; }
    public decimal Saldo { get; init; }
}

public sealed class ReceberRepository(NpgsqlDataSource dataSource)
{
    private const string CteAbertos = """
        WITH abertos AS (
            SELECT r.pessoa_uuid,
                   r.pessoa_nome,
                   coalesce(r.saldo, r.valor, 0)       AS saldo,
                   elite.fn_hoje() - r.data_vencimento AS dias
              FROM elite.conta_receber r
             WHERE r.status_normalizado IN ('ABERTA', 'PARCIAL')
               AND (@EmpresaId::smallint IS NULL OR r.empresa_id = @EmpresaId::smallint)
               AND (@Forma::text IS NULL OR r.forma_pagamento_nome = @Forma::text)
        )
        """;

    public async Task<(TotaisReceber Totais, IReadOnlyList<FaixaAtraso> Faixas, IReadOnlyList<ClienteDevedor> Clientes, DateTime? UltimaSync)>
        ResumoAsync(short? empresaId, string? forma, CancellationToken ct)
    {
        var sql = $"""
            {CteAbertos}
            SELECT to_char(elite.fn_hoje(), 'YYYY-MM-DD')                                      AS "Hoje",
                   coalesce(sum(saldo), 0)                                                    AS "TotalAberto",
                   count(*)::int                                                              AS "QtdAberto",
                   coalesce(sum(saldo) FILTER (WHERE dias > 0), 0)                            AS "Vencido",
                   (count(*) FILTER (WHERE dias > 0))::int                                    AS "QtdVencido",
                   coalesce(sum(saldo) FILTER (WHERE dias <= 0 OR dias IS NULL), 0)           AS "AVencer",
                   (count(*) FILTER (WHERE dias <= 0 OR dias IS NULL))::int                   AS "QtdAVencer",
                   coalesce(sum(saldo) FILTER (WHERE dias BETWEEN -7 AND 0), 0)               AS "Proximos7Dias",
                   (count(*) FILTER (WHERE dias BETWEEN -7 AND 0))::int                       AS "QtdProximos7Dias"
              FROM abertos;

            {CteAbertos}
            SELECT CASE
                       WHEN dias IS NULL OR dias <= 0 THEN 'A_VENCER'
                       WHEN dias <= 30 THEN '1_30'
                       WHEN dias <= 60 THEN '31_60'
                       WHEN dias <= 90 THEN '61_90'
                       ELSE 'MAIS_90'
                   END                     AS "Faixa",
                   sum(saldo)              AS "Saldo",
                   count(*)::int           AS "Quantidade"
              FROM abertos
             GROUP BY 1;

            {CteAbertos}
            SELECT coalesce(max(pessoa_nome), '(sem cliente)')        AS "Nome",
                   count(*)::int                                      AS "Quantidade",
                   sum(saldo)                                         AS "Aberto",
                   coalesce(sum(saldo) FILTER (WHERE dias > 0), 0)    AS "Vencido",
                   max(dias) FILTER (WHERE dias > 0)                  AS "MaiorAtraso"
              FROM abertos
             GROUP BY coalesce(pessoa_uuid, pessoa_nome, '')
             ORDER BY 4 DESC, 3 DESC
             LIMIT 10;

            SELECT max(fim)
              FROM elite.sync_execucao
             WHERE status = 'ok'
               AND (@EmpresaId::smallint IS NULL OR empresa_id = @EmpresaId::smallint);
            """;

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        using var grid = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { EmpresaId = empresaId, Forma = forma }, cancellationToken: ct));
        var totais = await grid.ReadSingleAsync<TotaisReceber>();
        var faixas = (await grid.ReadAsync<FaixaAtraso>()).ToList();
        var clientes = (await grid.ReadAsync<ClienteDevedor>()).ToList();
        var ultimaSync = await grid.ReadSingleAsync<DateTime?>();
        return (totais, faixas, clientes, ultimaSync);
    }

    public async Task<(IReadOnlyList<TituloReceber> Itens, SomaTitulos Soma)> TitulosAsync(FiltroTitulosReceber f, CancellationToken ct)
    {
        var where = new StringBuilder("WHERE (@EmpresaId::smallint IS NULL OR r.empresa_id = @EmpresaId::smallint)");
        if (f.Forma is not null) where.Append(" AND r.forma_pagamento_nome = @Forma");
        where.Append(f.Situacao switch
        {
            SituacaoReceber.Aberto => " AND r.status_normalizado IN ('ABERTA', 'PARCIAL')",
            SituacaoReceber.Vencido => " AND r.status_normalizado IN ('ABERTA', 'PARCIAL') AND r.data_vencimento < elite.fn_hoje()",
            SituacaoReceber.AVencer => " AND r.status_normalizado IN ('ABERTA', 'PARCIAL') AND (r.data_vencimento >= elite.fn_hoje() OR r.data_vencimento IS NULL)",
            SituacaoReceber.Baixado => " AND r.status_normalizado = 'BAIXADA'",
            _ => "",
        });
        if (!string.IsNullOrEmpty(f.Busca))
            where.Append(" AND (r.pessoa_nome ILIKE @Busca OR r.numero_documento ILIKE @Busca OR r.numero_documento = @BuscaNumero)");
        if (f.VencimentoDe is not null) where.Append(" AND r.data_vencimento >= @De::date");
        if (f.VencimentoAte is not null) where.Append(" AND r.data_vencimento <= @Ate::date");

        var ordem = f.Situacao == SituacaoReceber.Baixado ? "DESC" : "ASC";
        var sql = $"""
            SELECT r.id                                                  AS "Id",
                   r.empresa_id                                          AS "EmpresaId",
                   e.nome                                                AS "EmpresaNome",
                   r.pessoa_nome                                         AS "Cliente",
                   r.numero_documento                                    AS "Documento",
                   coalesce(r.parcela_descricao,
                            CASE WHEN r.parcela IS NOT NULL
                                 THEN r.parcela || '/' || coalesce(r.quantidade_parcela::text, '?') END) AS "Parcela",
                   r.forma_pagamento_nome                                AS "FormaPagamento",
                   r.tipo_normalizado                                    AS "Tipo",
                   r.status_normalizado                                  AS "Status",
                   to_char(r.data_emissao, 'YYYY-MM-DD')                 AS "Emissao",
                   to_char(r.data_vencimento, 'YYYY-MM-DD')              AS "Vencimento",
                   r.valor                                               AS "Valor",
                   coalesce(r.saldo, r.valor, 0)                         AS "Saldo",
                   elite.fn_hoje() - r.data_vencimento                   AS "DiasAtraso"
              FROM elite.conta_receber r
              JOIN elite.empresa e ON e.id = r.empresa_id
              {where}
             ORDER BY r.data_vencimento {ordem} NULLS LAST, r.id {ordem}
             LIMIT @Limite OFFSET @Deslocamento;

            SELECT count(*)::int                         AS "Total",
                   coalesce(sum(r.valor), 0)             AS "Valor",
                   coalesce(sum(coalesce(r.saldo, r.valor, 0)), 0) AS "Saldo"
              FROM elite.conta_receber r
              {where};
            """;

        var busca = string.IsNullOrEmpty(f.Busca)
            ? null
            : "%" + f.Busca.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        var buscaNumero = !string.IsNullOrEmpty(f.Busca) && f.Busca.All(char.IsAsciiDigit)
            ? (f.Busca.TrimStart('0') is { Length: > 0 } semZeros ? semZeros : "0")
            : null;

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        using var grid = await conn.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            EmpresaId = f.EmpresaId,
            Forma = f.Forma,
            Busca = busca,
            BuscaNumero = buscaNumero,
            De = f.VencimentoDe,
            Ate = f.VencimentoAte,
            Limite = f.Tamanho,
            Deslocamento = (f.Pagina - 1) * f.Tamanho,
        }, cancellationToken: ct));
        var itens = (await grid.ReadAsync<TituloReceber>()).ToList();
        var soma = await grid.ReadSingleAsync<SomaTitulos>();
        return (itens, soma);
    }

    public async Task<IReadOnlyList<string>> FormasPagamentoAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<string>(new CommandDefinition("""
            SELECT forma_pagamento_nome
              FROM elite.conta_receber
             WHERE forma_pagamento_nome IS NOT NULL AND forma_pagamento_nome <> ''
             GROUP BY forma_pagamento_nome
             ORDER BY forma_pagamento_nome
            """, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<(short Id, string Nome)>> EmpresasAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<(short, string)>(new CommandDefinition(
            "SELECT id, nome FROM elite.empresa ORDER BY nome, id", cancellationToken: ct))).ToList();
    }
}
