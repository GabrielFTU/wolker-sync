SET search_path TO elite, public;

CREATE MATERIALIZED VIEW elite.mv_fluxo_diario AS
SELECT
    t.empresa_id,
    t.data_vencimento,
    t.lado,
    sum(coalesce(t.valor, 0))::numeric(15,2) AS total_valor,
    sum(coalesce(t.saldo, 0))::numeric(15,2) AS total_saldo_aberto,
    count(*)::int                            AS quantidade
FROM elite.vw_titulos t
WHERE t.status_normalizado IN ('ABERTA', 'PARCIAL')
  AND t.data_vencimento IS NOT NULL
GROUP BY t.empresa_id, t.data_vencimento, t.lado;

CREATE UNIQUE INDEX ux_mv_fluxo_diario ON elite.mv_fluxo_diario (empresa_id, data_vencimento, lado);
CREATE INDEX ix_mv_fluxo_diario_venc   ON elite.mv_fluxo_diario (data_vencimento);

CREATE MATERIALIZED VIEW elite.mv_aging_receber AS
WITH base AS (
    SELECT
        t.empresa_id,
        coalesce(t.pessoa_uuid, '')          AS pessoa_uuid,
        t.pessoa_nome,
        coalesce(t.saldo, 0)                 AS saldo,
        elite.fn_hoje() - t.data_vencimento  AS dias_atraso
    FROM elite.vw_titulos t
    WHERE t.lado = 'RECEBER'
      AND t.status_normalizado IN ('ABERTA', 'PARCIAL')
), faixas AS (
    SELECT
        empresa_id,
        pessoa_uuid,
        pessoa_nome,
        saldo,
        CASE
            WHEN dias_atraso IS NULL OR dias_atraso <= 0 THEN 'A_VENCER'
            WHEN dias_atraso <= 30 THEN '1_30'
            WHEN dias_atraso <= 60 THEN '31_60'
            WHEN dias_atraso <= 90 THEN '61_90'
            ELSE 'MAIS_90'
        END AS faixa
    FROM base
)
SELECT
    empresa_id,
    pessoa_uuid,
    coalesce(max(pessoa_nome), '(sem pessoa)') AS pessoa_nome,
    faixa,
    CASE faixa WHEN 'A_VENCER' THEN 0 WHEN '1_30' THEN 1 WHEN '31_60' THEN 2
               WHEN '61_90' THEN 3 ELSE 4 END::smallint AS faixa_ordem,
    sum(saldo)::numeric(15,2)  AS saldo,
    count(*)::int              AS quantidade,
    elite.fn_hoje()            AS data_referencia
FROM faixas
GROUP BY empresa_id, pessoa_uuid, faixa;

CREATE UNIQUE INDEX ux_mv_aging_receber ON elite.mv_aging_receber (empresa_id, pessoa_uuid, faixa);
CREATE INDEX ix_mv_aging_receber_faixa  ON elite.mv_aging_receber (faixa_ordem);

CREATE MATERIALIZED VIEW elite.mv_aging_pagar AS
WITH base AS (
    SELECT
        t.empresa_id,
        coalesce(t.pessoa_uuid, '')          AS pessoa_uuid,
        t.pessoa_nome,
        coalesce(t.saldo, 0)                 AS saldo,
        elite.fn_hoje() - t.data_vencimento  AS dias_atraso
    FROM elite.vw_titulos t
    WHERE t.lado = 'PAGAR'
      AND t.status_normalizado IN ('ABERTA', 'PARCIAL')
), faixas AS (
    SELECT
        empresa_id,
        pessoa_uuid,
        pessoa_nome,
        saldo,
        CASE
            WHEN dias_atraso IS NULL OR dias_atraso <= 0 THEN 'A_VENCER'
            WHEN dias_atraso <= 30 THEN '1_30'
            WHEN dias_atraso <= 60 THEN '31_60'
            WHEN dias_atraso <= 90 THEN '61_90'
            ELSE 'MAIS_90'
        END AS faixa
    FROM base
)
SELECT
    empresa_id,
    pessoa_uuid,
    coalesce(max(pessoa_nome), '(sem pessoa)') AS pessoa_nome,
    faixa,
    CASE faixa WHEN 'A_VENCER' THEN 0 WHEN '1_30' THEN 1 WHEN '31_60' THEN 2
               WHEN '61_90' THEN 3 ELSE 4 END::smallint AS faixa_ordem,
    sum(saldo)::numeric(15,2)  AS saldo,
    count(*)::int              AS quantidade,
    elite.fn_hoje()            AS data_referencia
FROM faixas
GROUP BY empresa_id, pessoa_uuid, faixa;

CREATE UNIQUE INDEX ux_mv_aging_pagar ON elite.mv_aging_pagar (empresa_id, pessoa_uuid, faixa);
CREATE INDEX ix_mv_aging_pagar_faixa  ON elite.mv_aging_pagar (faixa_ordem);

CREATE MATERIALIZED VIEW elite.mv_despesa_competencia AS
SELECT
    p.empresa_id,
    date_trunc('month', coalesce(p.data_competencia, p.data_emissao))::date          AS mes_competencia,
    coalesce(a.conta_uuid, '')                                                       AS conta_uuid,
    coalesce(max(a.conta_descricao),
             CASE WHEN bool_or(a.id IS NULL) THEN '(sem apropriação)' ELSE '(sem descrição)' END)
                                                                                     AS conta_descricao,
    coalesce(cc.centro_custo_uuid, '')                                               AS centro_custo_uuid,
    coalesce(max(cc.centro_custo_descricao), '(sem centro de custo)')                AS centro_custo_descricao,
    sum(coalesce(cc.valor, a.valor, p.valor, 0))::numeric(15,2)                      AS valor,
    count(DISTINCT p.id)::int                                                        AS quantidade_titulos
FROM elite.conta_pagar p
LEFT JOIN elite.conta_pagar_apropriacao    a  ON a.conta_pagar_id = p.id
LEFT JOIN elite.conta_pagar_apropriacao_cc cc ON cc.apropriacao_id = a.id
WHERE p.status_normalizado NOT IN ('CANCELADA', 'RENEGOCIADA')
  AND p.tipo_normalizado NOT IN ('NOTA_CREDITO', 'ADIANTAMENTO')
  AND coalesce(p.data_competencia, p.data_emissao) IS NOT NULL
GROUP BY p.empresa_id, 2, 3, 5;

CREATE UNIQUE INDEX ux_mv_despesa_competencia
    ON elite.mv_despesa_competencia (empresa_id, mes_competencia, conta_uuid, centro_custo_uuid);
CREATE INDEX ix_mv_despesa_competencia_mes
    ON elite.mv_despesa_competencia (mes_competencia);
CREATE INDEX ix_mv_despesa_competencia_cc
    ON elite.mv_despesa_competencia (centro_custo_uuid, mes_competencia);

CREATE MATERIALIZED VIEW elite.mv_resumo_pessoa AS
SELECT
    t.empresa_id,
    t.lado,
    coalesce(t.pessoa_uuid, '')                                          AS pessoa_uuid,
    coalesce(max(t.pessoa_nome), '(sem pessoa)')                          AS pessoa_nome,
    sum(coalesce(t.valor, 0))::numeric(15,2)                              AS total_emitido,
    sum(coalesce(t.valor, 0) - coalesce(t.saldo, 0))::numeric(15,2)       AS total_pago,
    coalesce(sum(coalesce(t.saldo, 0))
        FILTER (WHERE t.status_normalizado IN ('ABERTA', 'PARCIAL')), 0)::numeric(15,2)
                                                                          AS total_aberto,
    coalesce(sum(coalesce(t.saldo, 0))
        FILTER (WHERE t.status_normalizado IN ('ABERTA', 'PARCIAL')
                  AND t.data_vencimento < elite.fn_hoje()), 0)::numeric(15,2)
                                                                          AS total_vencido,
    count(*)::int                                                         AS quantidade_titulos,
    max(t.data_emissao)                                                   AS ultima_emissao
FROM elite.vw_titulos t
WHERE t.status_normalizado NOT IN ('CANCELADA', 'RENEGOCIADA')
GROUP BY t.empresa_id, t.lado, coalesce(t.pessoa_uuid, '');

CREATE UNIQUE INDEX ux_mv_resumo_pessoa    ON elite.mv_resumo_pessoa (empresa_id, lado, pessoa_uuid);
CREATE INDEX ix_mv_resumo_pessoa_pessoa    ON elite.mv_resumo_pessoa (pessoa_uuid);
CREATE INDEX ix_mv_resumo_pessoa_vencido   ON elite.mv_resumo_pessoa (lado, total_vencido DESC);
CREATE INDEX ix_mv_resumo_pessoa_nome_trgm ON elite.mv_resumo_pessoa USING gin (pessoa_nome gin_trgm_ops);

CREATE MATERIALIZED VIEW elite.mv_indicadores AS
WITH h AS (SELECT elite.fn_hoje() AS hoje),
aberto AS (
    SELECT t.empresa_id, t.lado, t.data_vencimento, coalesce(t.saldo, 0) AS saldo
    FROM elite.vw_titulos t
    WHERE t.status_normalizado IN ('ABERTA', 'PARCIAL')
),
agg AS (
    SELECT
        e.id AS empresa_id,
        coalesce(sum(a.saldo) FILTER (WHERE a.lado = 'PAGAR'   AND a.data_vencimento >= h.hoje AND a.data_vencimento < h.hoje + 7),  0) AS a_pagar_7d,
        coalesce(sum(a.saldo) FILTER (WHERE a.lado = 'PAGAR'   AND a.data_vencimento >= h.hoje AND a.data_vencimento < h.hoje + 30), 0) AS a_pagar_30d,
        coalesce(sum(a.saldo) FILTER (WHERE a.lado = 'RECEBER' AND a.data_vencimento >= h.hoje AND a.data_vencimento < h.hoje + 7),  0) AS a_receber_7d,
        coalesce(sum(a.saldo) FILTER (WHERE a.lado = 'RECEBER' AND a.data_vencimento >= h.hoje AND a.data_vencimento < h.hoje + 30), 0) AS a_receber_30d,
        coalesce(sum(a.saldo) FILTER (WHERE a.lado = 'PAGAR'   AND a.data_vencimento < h.hoje), 0) AS vencido_pagar,
        coalesce(sum(a.saldo) FILTER (WHERE a.lado = 'RECEBER' AND a.data_vencimento < h.hoje), 0) AS vencido_receber,
        coalesce(sum(a.saldo) FILTER (WHERE a.lado = 'PAGAR'), 0)                                  AS aberto_pagar,
        coalesce(sum(a.saldo) FILTER (WHERE a.lado = 'RECEBER'), 0)                                AS aberto_receber
    FROM elite.empresa e
    CROSS JOIN h
    LEFT JOIN aberto a ON a.empresa_id = e.id
    GROUP BY e.id
)
SELECT
    empresa_id,
    a_pagar_7d::numeric(15,2)                AS a_pagar_7d,
    a_pagar_30d::numeric(15,2)               AS a_pagar_30d,
    a_receber_7d::numeric(15,2)              AS a_receber_7d,
    a_receber_30d::numeric(15,2)             AS a_receber_30d,
    vencido_pagar::numeric(15,2)             AS vencido_pagar,
    vencido_receber::numeric(15,2)           AS vencido_receber,
    aberto_pagar::numeric(15,2)              AS aberto_pagar,
    aberto_receber::numeric(15,2)            AS aberto_receber,
    CASE WHEN aberto_receber > 0
         THEN round(vencido_receber * 100.0 / aberto_receber, 2)
    END::numeric(7,2)                        AS inadimplencia_percentual,
    NULL::numeric(9,1)                       AS prazo_medio_recebimento_dias,
    now()                                    AS data_calculo
FROM agg;

CREATE UNIQUE INDEX ux_mv_indicadores ON elite.mv_indicadores (empresa_id);
