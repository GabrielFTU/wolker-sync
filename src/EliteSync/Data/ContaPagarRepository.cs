using Dapper;
using EliteSync.Api.Models;
using Npgsql;
using static EliteSync.Data.ConversaoData;

namespace EliteSync.Data;

public sealed class ContaPagarRepository(NpgsqlDataSource dataSource)
{
    private const string SqlUpsert = """
        INSERT INTO elite.conta_pagar AS t (
            empresa_id, uuid, pessoa_uuid, pessoa_nome, descricao, numero_documento, parcela, quantidade_parcela,
            parcela_descricao, forma_pagamento_uuid, forma_pagamento_nome, tipo, status_parcela,
            data_emissao, data_vencimento, data_competencia, valor, saldo, conferido, previsao,
            raw, sincronizado_em)
        VALUES (
            @EmpresaId, @Uuid, @PessoaUuid, @PessoaNome, @Descricao, @NumeroDocumento, @Parcela, @QuantidadeParcela,
            @ParcelaDescricao, @FormaPagamentoUuid, @FormaPagamentoNome, @Tipo, @StatusParcela,
            @DataEmissao::date, @DataVencimento::date, @DataCompetencia::date, @Valor, @Saldo, @Conferido, @Previsao,
            @Raw::jsonb, now())
        ON CONFLICT (empresa_id, uuid) DO UPDATE SET
            pessoa_uuid          = EXCLUDED.pessoa_uuid,
            pessoa_nome          = EXCLUDED.pessoa_nome,
            descricao            = EXCLUDED.descricao,
            numero_documento     = EXCLUDED.numero_documento,
            parcela              = EXCLUDED.parcela,
            quantidade_parcela   = EXCLUDED.quantidade_parcela,
            parcela_descricao    = EXCLUDED.parcela_descricao,
            forma_pagamento_uuid = EXCLUDED.forma_pagamento_uuid,
            forma_pagamento_nome = EXCLUDED.forma_pagamento_nome,
            tipo                 = EXCLUDED.tipo,
            status_parcela       = EXCLUDED.status_parcela,
            data_emissao         = EXCLUDED.data_emissao,
            data_vencimento      = EXCLUDED.data_vencimento,
            data_competencia     = EXCLUDED.data_competencia,
            valor                = EXCLUDED.valor,
            saldo                = EXCLUDED.saldo,
            conferido            = EXCLUDED.conferido,
            previsao             = EXCLUDED.previsao,
            raw                  = EXCLUDED.raw,
            sincronizado_em      = now()
        WHERE t.raw IS DISTINCT FROM EXCLUDED.raw
        RETURNING id AS "Id", (xmax = 0) AS "Inserido"
        """;

    private const string SqlApagarFilhos = """
        DELETE FROM elite.conta_pagar_apropriacao WHERE conta_pagar_id = @Id;
        DELETE FROM elite.conta_pagar_baixa       WHERE conta_pagar_id = @Id;
        """;

    private const string SqlApropriacao = """
        INSERT INTO elite.conta_pagar_apropriacao (conta_pagar_id, conta_uuid, conta_descricao, valor)
        VALUES (@ContaPagarId, @ContaUuid, @ContaDescricao, @Valor)
        RETURNING id
        """;

    private const string SqlCentroCusto = """
        INSERT INTO elite.conta_pagar_apropriacao_cc (apropriacao_id, centro_custo_uuid, centro_custo_descricao, valor)
        VALUES (@ApropriacaoId, @Uuid, @Descricao, @Valor)
        """;

    private const string SqlBaixa = """
        INSERT INTO elite.conta_pagar_baixa (conta_pagar_id, sequencia, data_baixa, valor_baixa, raw)
        VALUES (@ContaPagarId, @Sequencia, @DataBaixa::date, @ValorBaixa, @Raw::jsonb)
        """;

    public async Task<ResultadoGravacao> GravarLoteAsync(short empresaId, IReadOnlyList<ContaPagarNexus> titulos, CancellationToken ct)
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
                t.Uuid, t.PessoaUuid, t.PessoaNome, t.Descricao, t.NumeroDocumento, t.Parcela, t.QuantidadeParcela,
                t.ParcelaDescricao, t.FormaPagamentoUuid, t.FormaPagamentoNome, t.Tipo, t.StatusParcela,
                DataEmissao = ParaParametro(t.DataEmissao),
                DataVencimento = ParaParametro(t.DataVencimento),
                DataCompetencia = ParaParametro(t.DataCompetencia),
                t.Valor, t.Saldo, t.Conferido, t.Previsao, t.Raw,
            }, tx, cancellationToken: ct));

            if (linha is null) { inalterados++; continue; }

            if (linha.Inserido) inseridos++;
            else
            {
                atualizados++;
                await conn.ExecuteAsync(new CommandDefinition(SqlApagarFilhos, new { linha.Id }, tx, cancellationToken: ct));
            }

            foreach (var a in t.Apropriacoes)
            {
                var apropriacaoId = await conn.ExecuteScalarAsync<long>(new CommandDefinition(SqlApropriacao, new
                {
                    ContaPagarId = linha.Id, a.ContaUuid, a.ContaDescricao, a.Valor,
                }, tx, cancellationToken: ct));

                if (a.CentrosDeCusto.Count > 0)
                {
                    await conn.ExecuteAsync(new CommandDefinition(SqlCentroCusto,
                        a.CentrosDeCusto.Select(cc => new { ApropriacaoId = apropriacaoId, cc.Uuid, cc.Descricao, cc.Valor }),
                        tx, cancellationToken: ct));
                }
            }

            if (t.Baixas.Count > 0)
            {
                await conn.ExecuteAsync(new CommandDefinition(SqlBaixa,
                    t.Baixas.Select(b => new
                    {
                        ContaPagarId = linha.Id, b.Sequencia, DataBaixa = ParaParametro(b.Data), ValorBaixa = b.Valor, b.Raw,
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
              FROM elite.conta_pagar WHERE empresa_id = @EmpresaId GROUP BY tipo, tipo_normalizado
            UNION ALL
            SELECT 'status', status_parcela, status_normalizado, count(*)
              FROM elite.conta_pagar WHERE empresa_id = @EmpresaId GROUP BY status_parcela, status_normalizado
            ORDER BY 1, 4 DESC
            """;
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var linhas = await conn.QueryAsync<ContagemTipoStatus>(new CommandDefinition(sql, new { EmpresaId = empresaId }, cancellationToken: ct));
        return linhas.ToList();
    }
}
