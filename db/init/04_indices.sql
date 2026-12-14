SET search_path TO elite, public;

CREATE INDEX ix_conta_pagar_status_venc       ON elite.conta_pagar (status_normalizado, data_vencimento);
CREATE INDEX ix_conta_pagar_competencia       ON elite.conta_pagar (data_competencia);
CREATE INDEX ix_conta_pagar_tipo              ON elite.conta_pagar (tipo_normalizado);
CREATE INDEX ix_conta_pagar_pessoa_emissao    ON elite.conta_pagar (pessoa_uuid, data_emissao);
CREATE INDEX ix_conta_pagar_aberto_venc       ON elite.conta_pagar (data_vencimento)
    WHERE status_normalizado IN ('ABERTA', 'PARCIAL');
CREATE INDEX ix_conta_pagar_venc_uuid         ON elite.conta_pagar (data_vencimento, uuid);
CREATE INDEX ix_conta_pagar_pessoa_nome_trgm  ON elite.conta_pagar USING gin (pessoa_nome gin_trgm_ops);
CREATE INDEX ix_conta_pagar_num_doc_trgm      ON elite.conta_pagar USING gin (numero_documento gin_trgm_ops);

CREATE INDEX ix_cp_apropriacao_titulo         ON elite.conta_pagar_apropriacao (conta_pagar_uuid);
CREATE INDEX ix_cp_apropriacao_cc_aprop       ON elite.conta_pagar_apropriacao_cc (apropriacao_id);

CREATE INDEX ix_conta_receber_status_venc     ON elite.conta_receber (status_normalizado, data_vencimento);
CREATE INDEX ix_conta_receber_tipo            ON elite.conta_receber (tipo_normalizado);
CREATE INDEX ix_conta_receber_pessoa_emissao  ON elite.conta_receber (pessoa_uuid, data_emissao);
CREATE INDEX ix_conta_receber_aberto_venc     ON elite.conta_receber (data_vencimento)
    WHERE status_normalizado IN ('ABERTA', 'PARCIAL');
CREATE INDEX ix_conta_receber_venc_uuid       ON elite.conta_receber (data_vencimento, conta_uuid);
CREATE INDEX ix_conta_receber_pessoa_nome_trgm ON elite.conta_receber USING gin (pessoa_nome gin_trgm_ops);
CREATE INDEX ix_conta_receber_num_doc_trgm    ON elite.conta_receber USING gin (numero_documento gin_trgm_ops);

CREATE INDEX ix_sync_execucao_tipo_status_fim ON elite.sync_execucao (tipo, status, fim DESC);
CREATE INDEX ix_sync_carga_status             ON elite.sync_carga (status);
