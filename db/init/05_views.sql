SET search_path TO elite, public;

CREATE OR REPLACE VIEW elite.vw_titulos AS
SELECT
    'PAGAR'::text                           AS lado,
    p.id,
    p.empresa_id,
    p.uuid                                  AS uuid,
    p.pessoa_uuid,
    p.pessoa_nome,
    p.descricao                             AS descricao,
    p.numero_documento,
    p.parcela,
    p.parcela_descricao,
    p.forma_pagamento_nome,
    p.tipo_normalizado,
    p.status_normalizado,
    p.data_emissao,
    p.data_vencimento,
    p.data_competencia,
    p.valor,
    p.saldo,
    p.conferido,
    p.previsao
FROM elite.conta_pagar p

UNION ALL

SELECT
    'RECEBER'::text                           AS lado,
    r.id,
    r.empresa_id,
    r.conta_uuid                              AS uuid,
    r.pessoa_uuid,
    r.pessoa_nome,
    r.descricao_cobranca                      AS descricao,
    r.numero_documento,
    r.parcela,
    r.parcela_descricao,
    r.forma_pagamento_nome,
    r.tipo_normalizado,
    r.status_normalizado,
    r.data_emissao,
    r.data_vencimento,
    NULL::date                                AS data_competencia,
    r.valor,
    r.saldo,
    NULL::char(1)                             AS conferido,
    NULL::char(1)                             AS previsao
FROM elite.conta_receber r;
