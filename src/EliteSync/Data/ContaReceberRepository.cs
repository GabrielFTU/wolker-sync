using Dapper;
using EliteSync.Api.Models;
using Npgsql;
using static EliteSync.Data.ConversaoData;

namespace EliteSync.Data;

public sealed class ContaReceberRepository(NpgsqlDataSource dataSource)
{
    private const string SqlUpsert = """
        INSERT INTO elite.conta_receber AS t (
            conta_uuid, id_nexus, pessoa_uuid, pessoa_nome, descricao_cobranca, numero_documento, parcela,
            quantidade_parcela, parcela_descricao, forma_pagamento_uuid, forma_pagamento_nome, id_impressao,
            tipo, status_parcela, data_emissao, data_vencimento, valor, saldo, raw, sincronizado_em)
        VALUES (
            @ContaUuid, @IdNexus, @PessoaUuid, @PessoaNome, @DescricaoCobranca, @NumeroDocumento, @Parcela,
            @QuantidadeParcela, @ParcelaDescricao, @FormaPagamentoUuid, @FormaPagamentoNome, @IdImpressao,
            @Tipo, @StatusParcela, @DataEmissao::date, @DataVencimento::date, @Valor, @Saldo, @Raw::jsonb, now())
        ON CONFLICT (conta_uuid) DO UPDATE SET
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
        RETURNING (xmax = 0) AS inserido
        """;

    private const string SqlApagarBaixas = "DELETE FROM elite.conta_receber_baixa WHERE conta_receber_uuid = @ContaUuid";

    private const string SqlBaixa = """
        INSERT INTO elite.conta_receber_baixa (
            conta_receber_uuid, sequencia, baixa_uuid, data_baixa, valor_baixa, multa, juros, desconto, total, raw)
        VALUES (
            @ContaReceberUuid, @Sequencia, @BaixaUuid, @DataBaixa::date, @ValorBaixa, @Multa, @Juros, @Desconto, @Total, @Raw::jsonb)
        """;

    public async Task<ResultadoGravacao> GravarLoteAsync(IReadOnlyList<ContaReceberNexus> titulos, CancellationToken ct)
    {
        if (titulos.Count == 0) return default;

        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        int inseridos = 0, atualizados = 0, inalterados = 0;

        foreach (var t in titulos)
        {
            var inserido = await conn.QuerySingleOrDefaultAsync<bool?>(new CommandDefinition(SqlUpsert, new
            {
                t.ContaUuid, t.IdNexus, t.PessoaUuid, t.PessoaNome, t.DescricaoCobranca, t.NumeroDocumento, t.Parcela,
                t.QuantidadeParcela, t.ParcelaDescricao, t.FormaPagamentoUuid, t.FormaPagamentoNome, t.IdImpressao,
                t.Tipo, t.StatusParcela,
                DataEmissao = ParaParametro(t.DataEmissao),
                DataVencimento = ParaParametro(t.DataVencimento),
                t.Valor, t.Saldo, t.Raw,
            }, tx, cancellationToken: ct));

            if (inserido is null) { inalterados++; continue; }

            if (inserido.Value) inseridos++;
            else
            {
                atualizados++;
                await conn.ExecuteAsync(new CommandDefinition(SqlApagarBaixas, new { t.ContaUuid }, tx, cancellationToken: ct));
            }

            if (t.Baixas.Count > 0)
            {
                await conn.ExecuteAsync(new CommandDefinition(SqlBaixa,
                    t.Baixas.Select(b => new
                    {
                        ContaReceberUuid = t.ContaUuid, b.Sequencia, BaixaUuid = b.Uuid, DataBaixa = ParaParametro(b.Data),
                        ValorBaixa = b.Valor, b.Multa, b.Juros, b.Desconto, b.Total, b.Raw,
                    }),
                    tx, cancellationToken: ct));
            }
        }

        await tx.CommitAsync(ct);
        return new ResultadoGravacao(inseridos, atualizados, inalterados);
    }

    public async Task<IReadOnlyList<ContagemTipoStatus>> ContarTiposStatusAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT 'tipo' AS "Campo", tipo AS "ValorApi", tipo_normalizado AS "Normalizado", count(*) AS "Quantidade"
              FROM elite.conta_receber GROUP BY tipo, tipo_normalizado
            UNION ALL
            SELECT 'status', status_parcela, status_normalizado, count(*)
              FROM elite.conta_receber GROUP BY status_parcela, status_normalizado
            ORDER BY 1, 4 DESC
            """;
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var linhas = await conn.QueryAsync<ContagemTipoStatus>(new CommandDefinition(sql, cancellationToken: ct));
        return linhas.ToList();
    }
}
