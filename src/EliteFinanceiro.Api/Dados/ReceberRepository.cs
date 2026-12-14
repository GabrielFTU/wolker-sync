using System.Text;
using Dapper;
using Npgsql;

namespace EliteFinanceiro.Api.Dados;

public enum SituacaoReceber { Aberto, Vencido, AVencer, Baixado, Todos }
public enum OrdemTitulos { Vencimento, Descricao, Cliente, Valor }

public sealed record FiltroBase(short? EmpresaId, string? Forma, string? Tipo);

public sealed record FiltroTitulosReceber(FiltroBase Base, SituacaoReceber Situacao, string? Busca,
    DateTime? VencimentoDe, DateTime? VencimentoAte, DateTime? EmissaoDe, DateTime? EmissaoAte,
    OrdemTitulos Ordem, bool AgruparPorMes, int Pagina, int Tamanho);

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

public sealed class GrupoSaldo
{
    public string Chave { get; init; } = "";
    public string Rotulo { get; init; } = "";
    public int Quantidade { get; init; }
    public decimal Saldo { get; init; }
    public decimal Vencido { get; init; }
}

public sealed class TituloReceber
{
    public long Id { get; init; }
    public short EmpresaId { get; init; }
    public string EmpresaNome { get; init; } = "";
    public string? Cliente { get; init; }
    public string? Descricao { get; init; }
    public string? Documento { get; init; }
    public string? Parcela { get; init; }
    public string? FormaPagamento { get; init; }
    public string? Tipo { get; init; }
    public string? Status { get; init; }
    public string? Emissao { get; init; }
    public string? Vencimento { get; init; }
    public string? MesVencimento { get; init; }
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

public sealed class SomaMes
{
    public string? Mes { get; init; }
    public int Quantidade { get; init; }
    public decimal Valor { get; init; }
    public decimal Saldo { get; init; }
}

public sealed class DetalheTituloReceber
{
    public long Id { get; init; }
    public string EmpresaNome { get; init; } = "";
    public string EmpresaCnpj { get; init; } = "";
    public string ContaUuid { get; init; } = "";
    public long? IdNexus { get; init; }
    public string? Cliente { get; init; }
    public string? Descricao { get; init; }
    public string? Documento { get; init; }
    public int? Parcela { get; init; }
    public int? QuantidadeParcela { get; init; }
    public string? ParcelaDescricao { get; init; }
    public string? FormaPagamento { get; init; }
    public string? IdImpressao { get; init; }
    public string? TipoOriginal { get; init; }
    public string? Tipo { get; init; }
    public string? StatusOriginal { get; init; }
    public string? Status { get; init; }
    public string? Emissao { get; init; }
    public string? Vencimento { get; init; }
    public decimal? Valor { get; init; }
    public decimal Saldo { get; init; }
    public int? DiasAtraso { get; init; }
    public DateTime SincronizadoEm { get; init; }
}

public sealed class BaixaTitulo
{
    public int Sequencia { get; init; }
    public string? Data { get; init; }
    public decimal? Valor { get; init; }
    public decimal? Multa { get; init; }
    public decimal? Juros { get; init; }
    public decimal? Desconto { get; init; }
    public decimal? Total { get; init; }
}

public sealed class TotaisRecebimento
{
    public decimal RecebidoBruto { get; init; }
    public int QtdRecebimentos { get; init; }
    public decimal Estornos { get; init; }
    public int QtdEstornos { get; init; }
    public decimal Liquido { get; init; }
}

public sealed class Estorno
{
    public long TituloId { get; init; }
    public string? Cliente { get; init; }
    public string? Documento { get; init; }
    public string? Parcela { get; init; }
    public string? FormaPagamento { get; init; }
    public string EmpresaNome { get; init; } = "";
    public string? Data { get; init; }
    public decimal Valor { get; init; }
    public string? Status { get; init; }
    public decimal Saldo { get; init; }
}

public sealed class ReceberRepository(NpgsqlDataSource dataSource)
{
    private const string FiltroComum = """
        (@EmpresaId::smallint IS NULL OR r.empresa_id = @EmpresaId::smallint)
        AND (@Forma::text IS NULL OR r.forma_pagamento_nome = @Forma::text)
        AND (@Tipo::text IS NULL OR r.tipo_normalizado = @Tipo::text)
        """;

    private const string CteAbertos = $"""
        WITH abertos AS (
            SELECT r.empresa_id,
                   r.pessoa_uuid,
                   r.pessoa_nome,
                   r.forma_pagamento_nome,
                   r.data_vencimento,
                   coalesce(r.saldo, r.valor, 0)       AS saldo,
                   elite.fn_hoje() - r.data_vencimento AS dias
              FROM elite.conta_receber r
             WHERE r.status_normalizado IN ('ABERTA', 'PARCIAL')
               AND {FiltroComum}
        )
        """;

    private static object Parametros(FiltroBase f, object? extra = null)
    {
        var p = new DynamicParameters(new { f.EmpresaId, f.Forma, f.Tipo });
        if (extra is not null) p.AddDynamicParams(extra);
        return p;
    }

    public sealed record Resumo(TotaisReceber Totais, IReadOnlyList<FaixaAtraso> Faixas, IReadOnlyList<ClienteDevedor> Clientes,
        IReadOnlyList<GrupoSaldo> PorForma, IReadOnlyList<GrupoSaldo> PorEmpresa, IReadOnlyList<GrupoSaldo> PorMes, DateTime? UltimaSync);

    public async Task<Resumo> ResumoAsync(FiltroBase f, CancellationToken ct)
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

            {CteAbertos}
            SELECT coalesce(forma_pagamento_nome, '')                  AS "Chave",
                   coalesce(forma_pagamento_nome, '(sem forma)')       AS "Rotulo",
                   count(*)::int                                       AS "Quantidade",
                   sum(saldo)                                          AS "Saldo",
                   coalesce(sum(saldo) FILTER (WHERE dias > 0), 0)     AS "Vencido"
              FROM abertos
             GROUP BY 1, 2
             ORDER BY 4 DESC;

            {CteAbertos}
            SELECT a.empresa_id::text                                  AS "Chave",
                   e.nome                                              AS "Rotulo",
                   count(*)::int                                       AS "Quantidade",
                   sum(a.saldo)                                        AS "Saldo",
                   coalesce(sum(a.saldo) FILTER (WHERE a.dias > 0), 0) AS "Vencido"
              FROM abertos a
              JOIN elite.empresa e ON e.id = a.empresa_id
             GROUP BY 1, 2
             ORDER BY 4 DESC;

            {CteAbertos}
            SELECT coalesce(to_char(date_trunc('month', data_vencimento), 'YYYY-MM'), '') AS "Chave",
                   coalesce(to_char(date_trunc('month', data_vencimento), 'YYYY-MM'), '(sem vencimento)') AS "Rotulo",
                   count(*)::int                                       AS "Quantidade",
                   sum(saldo)                                          AS "Saldo",
                   coalesce(sum(saldo) FILTER (WHERE dias > 0), 0)     AS "Vencido"
              FROM abertos
             GROUP BY 1, 2
             ORDER BY 1 NULLS LAST;

            SELECT max(fim)
              FROM elite.sync_execucao
             WHERE status = 'ok'
               AND (@EmpresaId::smallint IS NULL OR empresa_id = @EmpresaId::smallint);
            """;

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        using var grid = await conn.QueryMultipleAsync(new CommandDefinition(sql, Parametros(f), cancellationToken: ct));
        var totais = await grid.ReadSingleAsync<TotaisReceber>();
        var faixas = (await grid.ReadAsync<FaixaAtraso>()).ToList();
        var clientes = (await grid.ReadAsync<ClienteDevedor>()).ToList();
        var porForma = (await grid.ReadAsync<GrupoSaldo>()).ToList();
        var porEmpresa = (await grid.ReadAsync<GrupoSaldo>()).ToList();
        var porMes = (await grid.ReadAsync<GrupoSaldo>()).ToList();
        var ultimaSync = await grid.ReadSingleAsync<DateTime?>();
        return new Resumo(totais, faixas, clientes, porForma, porEmpresa, porMes, ultimaSync);
    }

    public async Task<(IReadOnlyList<TituloReceber> Itens, SomaTitulos Soma, IReadOnlyList<SomaMes> Meses)> TitulosAsync(
        FiltroTitulosReceber f, CancellationToken ct)
    {
        var where = new StringBuilder("WHERE " + FiltroComum);
        where.Append(f.Situacao switch
        {
            SituacaoReceber.Aberto => " AND r.status_normalizado IN ('ABERTA', 'PARCIAL')",
            SituacaoReceber.Vencido => " AND r.status_normalizado IN ('ABERTA', 'PARCIAL') AND r.data_vencimento < elite.fn_hoje()",
            SituacaoReceber.AVencer => " AND r.status_normalizado IN ('ABERTA', 'PARCIAL') AND (r.data_vencimento >= elite.fn_hoje() OR r.data_vencimento IS NULL)",
            SituacaoReceber.Baixado => " AND r.status_normalizado = 'BAIXADA'",
            _ => "",
        });
        if (!string.IsNullOrEmpty(f.Busca))
            where.Append(" AND (r.pessoa_nome ILIKE @Busca OR r.numero_documento ILIKE @Busca OR r.descricao_cobranca ILIKE @Busca OR r.numero_documento = @BuscaNumero)");
        if (f.VencimentoDe is not null) where.Append(" AND r.data_vencimento >= @VencDe::date");
        if (f.VencimentoAte is not null) where.Append(" AND r.data_vencimento <= @VencAte::date");
        if (f.EmissaoDe is not null) where.Append(" AND r.data_emissao >= @EmiDe::date");
        if (f.EmissaoAte is not null) where.Append(" AND r.data_emissao <= @EmiAte::date");

        var dir = f.Situacao == SituacaoReceber.Baixado ? "DESC" : "ASC";
        var ordemItem = f.Ordem switch
        {
            OrdemTitulos.Descricao => $"lower(nullif(btrim(r.descricao_cobranca), '')) ASC NULLS LAST, r.data_vencimento {dir} NULLS LAST, r.id {dir}",
            OrdemTitulos.Cliente => $"lower(nullif(btrim(r.pessoa_nome), '')) ASC NULLS LAST, r.data_vencimento {dir} NULLS LAST, r.id {dir}",
            OrdemTitulos.Valor => $"coalesce(r.saldo, r.valor, 0) DESC, r.data_vencimento {dir} NULLS LAST, r.id {dir}",
            _ => $"r.data_vencimento {dir} NULLS LAST, r.id {dir}",
        };
        var ordem = f.AgruparPorMes
            ? $"date_trunc('month', r.data_vencimento) {dir} NULLS LAST, {ordemItem}"
            : ordemItem;

        var sql = $"""
            SELECT r.id                                                  AS "Id",
                   r.empresa_id                                          AS "EmpresaId",
                   e.nome                                                AS "EmpresaNome",
                   r.pessoa_nome                                         AS "Cliente",
                   r.descricao_cobranca                                  AS "Descricao",
                   r.numero_documento                                    AS "Documento",
                   coalesce(r.parcela_descricao,
                            CASE WHEN r.parcela IS NOT NULL
                                 THEN r.parcela || '/' || coalesce(r.quantidade_parcela::text, '?') END) AS "Parcela",
                   r.forma_pagamento_nome                                AS "FormaPagamento",
                   r.tipo_normalizado                                    AS "Tipo",
                   r.status_normalizado                                  AS "Status",
                   to_char(r.data_emissao, 'YYYY-MM-DD')                 AS "Emissao",
                   to_char(r.data_vencimento, 'YYYY-MM-DD')              AS "Vencimento",
                   to_char(date_trunc('month', r.data_vencimento), 'YYYY-MM') AS "MesVencimento",
                   r.valor                                               AS "Valor",
                   coalesce(r.saldo, r.valor, 0)                         AS "Saldo",
                   elite.fn_hoje() - r.data_vencimento                   AS "DiasAtraso"
              FROM elite.conta_receber r
              JOIN elite.empresa e ON e.id = r.empresa_id
              {where}
             ORDER BY {ordem}
             LIMIT @Limite OFFSET @Deslocamento;

            SELECT count(*)::int                                   AS "Total",
                   coalesce(sum(r.valor), 0)                       AS "Valor",
                   coalesce(sum(coalesce(r.saldo, r.valor, 0)), 0) AS "Saldo"
              FROM elite.conta_receber r
              {where};

            SELECT to_char(date_trunc('month', r.data_vencimento), 'YYYY-MM') AS "Mes",
                   count(*)::int                                   AS "Quantidade",
                   coalesce(sum(r.valor), 0)                       AS "Valor",
                   coalesce(sum(coalesce(r.saldo, r.valor, 0)), 0) AS "Saldo"
              FROM elite.conta_receber r
              {where}
               AND @Agrupar
             GROUP BY 1
             ORDER BY 1 NULLS LAST;
            """;

        var busca = string.IsNullOrEmpty(f.Busca)
            ? null
            : "%" + f.Busca.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        var buscaNumero = !string.IsNullOrEmpty(f.Busca) && f.Busca.All(char.IsAsciiDigit)
            ? (f.Busca.TrimStart('0') is { Length: > 0 } semZeros ? semZeros : "0")
            : null;

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        using var grid = await conn.QueryMultipleAsync(new CommandDefinition(sql, Parametros(f.Base, new
        {
            Busca = busca,
            BuscaNumero = buscaNumero,
            VencDe = f.VencimentoDe,
            VencAte = f.VencimentoAte,
            EmiDe = f.EmissaoDe,
            EmiAte = f.EmissaoAte,
            Agrupar = f.AgruparPorMes,
            Limite = f.Tamanho,
            Deslocamento = (f.Pagina - 1) * f.Tamanho,
        }), cancellationToken: ct));
        var itens = (await grid.ReadAsync<TituloReceber>()).ToList();
        var soma = await grid.ReadSingleAsync<SomaTitulos>();
        var meses = (await grid.ReadAsync<SomaMes>()).ToList();
        return (itens, soma, meses);
    }

    public async Task<(DetalheTituloReceber? Titulo, IReadOnlyList<BaixaTitulo> Baixas)> DetalheAsync(long id, CancellationToken ct)
    {
        const string sql = """
            SELECT r.id                                     AS "Id",
                   e.nome                                   AS "EmpresaNome",
                   e.cnpj                                   AS "EmpresaCnpj",
                   r.conta_uuid                             AS "ContaUuid",
                   r.id_nexus                               AS "IdNexus",
                   r.pessoa_nome                            AS "Cliente",
                   r.descricao_cobranca                     AS "Descricao",
                   r.numero_documento                       AS "Documento",
                   r.parcela                                AS "Parcela",
                   r.quantidade_parcela                     AS "QuantidadeParcela",
                   r.parcela_descricao                      AS "ParcelaDescricao",
                   r.forma_pagamento_nome                   AS "FormaPagamento",
                   r.id_impressao                           AS "IdImpressao",
                   r.tipo                                   AS "TipoOriginal",
                   r.tipo_normalizado                       AS "Tipo",
                   r.status_parcela                         AS "StatusOriginal",
                   r.status_normalizado                     AS "Status",
                   to_char(r.data_emissao, 'YYYY-MM-DD')    AS "Emissao",
                   to_char(r.data_vencimento, 'YYYY-MM-DD') AS "Vencimento",
                   r.valor                                  AS "Valor",
                   coalesce(r.saldo, r.valor, 0)            AS "Saldo",
                   elite.fn_hoje() - r.data_vencimento      AS "DiasAtraso",
                   r.sincronizado_em                        AS "SincronizadoEm"
              FROM elite.conta_receber r
              JOIN elite.empresa e ON e.id = r.empresa_id
             WHERE r.id = @Id;

            SELECT b.sequencia                           AS "Sequencia",
                   to_char(b.data_baixa, 'YYYY-MM-DD')   AS "Data",
                   b.valor_baixa                         AS "Valor",
                   b.multa                               AS "Multa",
                   b.juros                               AS "Juros",
                   b.desconto                            AS "Desconto",
                   b.total                               AS "Total"
              FROM elite.conta_receber_baixa b
             WHERE b.conta_receber_id = @Id
             ORDER BY b.sequencia;
            """;
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        using var grid = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct));
        var titulo = await grid.ReadSingleOrDefaultAsync<DetalheTituloReceber>();
        var baixas = (await grid.ReadAsync<BaixaTitulo>()).ToList();
        return (titulo, baixas);
    }

    public sealed record Recebimentos(TotaisRecebimento Totais, IReadOnlyList<GrupoSaldo> PorMes, IReadOnlyList<GrupoSaldo> PorForma,
        IReadOnlyList<Estorno> Estornos);

    public async Task<Recebimentos> RecebimentosAsync(FiltroBase f, DateTime de, DateTime ate, CancellationToken ct)
    {
        const string cte = $"""
            WITH mov AS (
                SELECT r.id, r.empresa_id, r.pessoa_nome, r.numero_documento, r.parcela_descricao, r.forma_pagamento_nome,
                       r.status_normalizado, coalesce(r.saldo, r.valor, 0) AS saldo,
                       b.data_baixa, coalesce(b.total, b.valor_baixa, 0) AS v
                  FROM elite.conta_receber_baixa b
                  JOIN elite.conta_receber r ON r.id = b.conta_receber_id
                 WHERE b.data_baixa BETWEEN @De::date AND @Ate::date
                   AND {FiltroComum}
            )
            """;
        var sql = $"""
            {cte}
            SELECT coalesce(sum(v) FILTER (WHERE v > 0), 0)  AS "RecebidoBruto",
                   (count(*) FILTER (WHERE v > 0))::int      AS "QtdRecebimentos",
                   coalesce(sum(v) FILTER (WHERE v < 0), 0)  AS "Estornos",
                   (count(*) FILTER (WHERE v < 0))::int      AS "QtdEstornos",
                   coalesce(sum(v), 0)                       AS "Liquido"
              FROM mov;

            {cte}
            SELECT to_char(date_trunc('month', data_baixa), 'YYYY-MM') AS "Chave",
                   to_char(date_trunc('month', data_baixa), 'YYYY-MM') AS "Rotulo",
                   (count(*) FILTER (WHERE v > 0))::int                AS "Quantidade",
                   coalesce(sum(v), 0)                                 AS "Saldo",
                   coalesce(sum(v) FILTER (WHERE v < 0), 0)            AS "Vencido"
              FROM mov
             GROUP BY 1, 2
             ORDER BY 1;

            {cte}
            SELECT coalesce(forma_pagamento_nome, '')             AS "Chave",
                   coalesce(forma_pagamento_nome, '(sem forma)')  AS "Rotulo",
                   (count(*) FILTER (WHERE v > 0))::int           AS "Quantidade",
                   coalesce(sum(v), 0)                            AS "Saldo",
                   coalesce(sum(v) FILTER (WHERE v < 0), 0)       AS "Vencido"
              FROM mov
             GROUP BY 1, 2
             ORDER BY 4 DESC;

            {cte}
            SELECT m.id                                 AS "TituloId",
                   m.pessoa_nome                        AS "Cliente",
                   m.numero_documento                   AS "Documento",
                   m.parcela_descricao                  AS "Parcela",
                   m.forma_pagamento_nome               AS "FormaPagamento",
                   e.nome                               AS "EmpresaNome",
                   to_char(m.data_baixa, 'YYYY-MM-DD')  AS "Data",
                   m.v                                  AS "Valor",
                   m.status_normalizado                 AS "Status",
                   m.saldo                              AS "Saldo"
              FROM mov m
              JOIN elite.empresa e ON e.id = m.empresa_id
             WHERE m.v < 0
             ORDER BY m.data_baixa DESC, m.id
             LIMIT 300;
            """;
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        using var grid = await conn.QueryMultipleAsync(new CommandDefinition(sql, Parametros(f, new { De = de, Ate = ate }), cancellationToken: ct));
        var totais = await grid.ReadSingleAsync<TotaisRecebimento>();
        var porMes = (await grid.ReadAsync<GrupoSaldo>()).ToList();
        var porForma = (await grid.ReadAsync<GrupoSaldo>()).ToList();
        var estornos = (await grid.ReadAsync<Estorno>()).ToList();
        return new Recebimentos(totais, porMes, porForma, estornos);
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

    public async Task<IReadOnlyList<string>> TiposAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<string>(new CommandDefinition("""
            SELECT tipo_normalizado
              FROM elite.conta_receber
             WHERE tipo_normalizado IS NOT NULL
             GROUP BY tipo_normalizado
             ORDER BY tipo_normalizado
            """, cancellationToken: ct))).ToList();
    }

    public async Task<IReadOnlyList<(short Id, string Nome)>> EmpresasAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return (await conn.QueryAsync<(short, string)>(new CommandDefinition(
            "SELECT id, nome FROM elite.empresa ORDER BY nome, id", cancellationToken: ct))).ToList();
    }
}
