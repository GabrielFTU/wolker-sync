using Dapper;
using EliteSync.Api.Models;
using Npgsql;
using static EliteSync.Data.ConversaoData;

namespace EliteSync.Data;

public sealed class ContaReceberRepository(NpgsqlDataSource dataSource)
{
    private const string SqlUpsert = """
        INSERT INTO elite.conta_receber AS t (
            empresa_id, conta_uuid, id_nexus, pessoa_uuid, pessoa_nome, descricao_cobranca, numero_documento, parcela,
            quantidade_parcela, parcela_descricao, forma_pagamento_uuid, forma_pagamento_nome, id_impressao,
            tipo, status_parcela, data_emissao, data_vencimento, valor, saldo, raw, sincronizado_em)
        VALUES (
            @EmpresaId, @ContaUuid, @IdNexus, @PessoaUuid, @PessoaNome, @DescricaoCobranca, @NumeroDocumento, @Parcela,
            @QuantidadeParcela, @ParcelaDescricao, @FormaPagamentoUuid, @FormaPagamentoNome, @IdImpressao,
            @Tipo, @StatusParcela, @DataEmissao::date, @DataVencimento::date, @Valor, @Saldo, @Raw::jsonb, now())
        ON CONFLICT (empresa_id, conta_uuid) DO UPDATE SET
            id_nexus             = EXCLUDED.id_nexus,
            pessoa_uuid          = EXCLUDED.pessoa_uuid,
            pessoa_nome          = EXCLUDED.pessoa_nome,
            descricao_cobranca   = EXCLUDED.descricao_cobranca,
            numero_documento     = EXCLUDED.numero_documento,
            parcela              = EXCLUDED.parcela,
            quantidade_parcela   = EXCLUDED.quantidade_parcela,
            parcela_descricao    = EXCLUDED.parcela_descricao,
            forma_pagamento_uuid = EXCLUDED.forma_pagamento_uuid,
            forma_pagamento_nome = EXCLUDED.forma_pagamento_nome,
            id_impressao         = EXCLUDED.id_impressao,
            tipo                 = EXCLUDED.tipo,
            status_parcela       = EXCLUDED.status_parcela,
            data_emissao         = EXCLUDED.data_emissao,
            data_vencimento      = EXCLUDED.data_vencimento,
            valor                = EXCLUDED.valor,
            saldo                = EXCLUDED.saldo,
            raw                  = EXCLUDED.raw,
            sincronizado_em      = now()
        WHERE t.raw IS DISTINCT FROM EXCLUDED.raw
        RETURNING id AS "Id", (xmax = 0) AS "Inserido"
        """;

    private const string SqlApagarBaixas = "DELETE FROM elite.conta_receber_baixa WHERE conta_receber_id = @Id";

    private const string SqlBaixa = """
        INSERT INTO elite.conta_receber_baixa (
            conta_receber_id, sequencia, baixa_uuid, data_baixa, valor_baixa, multa, juros, desconto, total, raw)
        VALUES (
            @ContaReceberId, @Sequencia, @BaixaUuid, @DataBaixa::date, @ValorBaixa, @Multa, @Juros, @Desconto, @Total, @Raw::jsonb)
        """;

    public async Task<ResultadoGravacao> GravarLoteAsync(short empresaId, IReadOnlyList<ContaReceberNexus> titulos, CancellationToken ct)
    {
        if (titulos.Count == 0) return default;

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        int inseridos = 0, atualizados = 0, inalterados = 0;

        foreach (var t in titulos)
        {
            var linha = await conn.QuerySingleOrDefaultAsync<LinhaUpsert>(new CommandDefinition(SqlUpsert, new
            {
                EmpresaId = empresaId,
                t.ContaUuid, t.IdNexus, t.PessoaUuid, t.PessoaNome, t.DescricaoCobranca, t.NumeroDocumento, t.Parcela,
                t.QuantidadeParcela, t.ParcelaDescricao, t.FormaPagamentoUuid, t.FormaPagamentoNome, t.IdImpressao,
                t.Tipo, t.StatusParcela,
                DataEmissao = ParaParametro(t.DataEmissao),
                DataVencimento = ParaParametro(t.DataVencimento),
                t.Valor, t.Saldo, t.Raw,
            }, tx, cancellationToken: ct));

            if (linha is null) { inalterados++; continue; }

            if (linha.Inserido) inseridos++;
            else
            {
                atualizados++;
                await conn.ExecuteAsync(new CommandDefinition(SqlApagarBaixas, new { linha.Id }, tx, cancellationToken: ct));
            }

            if (t.Baixas.Count > 0)
            {
                await conn.ExecuteAsync(new CommandDefinition(SqlBaixa,
                    t.Baixas.Select(b => new
                    {
                        ContaReceberId = linha.Id, b.Sequencia, BaixaUuid = b.Uuid, DataBaixa = ParaParametro(b.Data),
                        ValorBaixa = b.Valor, b.Multa, b.Juros, b.Desconto, b.Total, b.Raw,
                    }),
                    tx, cancellationToken: ct));
            }
        }

        await tx.CommitAsync(ct);
        return new ResultadoGravacao(inseridos, atualizados, inalterados);
    }

    public async Task<IReadOnlyList<ContagemTipoStatus>> ContarTiposStatusAsync(short empresaId, CancellationToken ct)
    {
        const string sql = """
            SELECT 'tipo' AS "Campo", tipo AS "ValorApi", tipo_normalizado AS "Normalizado", count(*) AS "Quantidade"
              FROM elite.conta_receber WHERE empresa_id = @EmpresaId GROUP BY tipo, tipo_normalizado
            UNION ALL
            SELECT 'status', status_parcela, status_normalizado, count(*)
              FROM elite.conta_receber WHERE empresa_id = @EmpresaId GROUP BY status_parcela, status_normalizado
            ORDER BY 1, 4 DESC
            """;
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var linhas = await conn.QueryAsync<ContagemTipoStatus>(new CommandDefinition(sql, new { EmpresaId = empresaId }, cancellationToken: ct));
        return linhas.ToList();
    }

    public async Task<(long Pagar, long Receber)> ContarUuidsRepetidosEntreEmpresasAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleAsync<(long, long)>(new CommandDefinition("""
            SELECT
              (SELECT count(*) FROM (SELECT uuid FROM elite.conta_pagar GROUP BY uuid HAVING count(*) > 1) p),
              (SELECT count(*) FROM (SELECT conta_uuid FROM elite.conta_receber GROUP BY conta_uuid HAVING count(*) > 1) r)
            """, cancellationToken: ct));
    }
}
