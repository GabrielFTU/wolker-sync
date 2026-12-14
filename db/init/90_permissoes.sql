SET search_path TO elite, public;

DO $$
BEGIN
    EXECUTE format('REVOKE ALL ON DATABASE %I FROM PUBLIC', current_database());
    EXECUTE format('GRANT CONNECT, TEMPORARY ON DATABASE %I TO elite_sync', current_database());
    EXECUTE format('GRANT CONNECT ON DATABASE %I TO app_leitura', current_database());
END
$$;

REVOKE ALL ON SCHEMA elite FROM PUBLIC;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
REVOKE EXECUTE ON ALL FUNCTIONS IN SCHEMA elite FROM PUBLIC;

GRANT USAGE ON SCHEMA elite TO elite_sync;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA elite TO elite_sync;
GRANT USAGE, SELECT, UPDATE ON ALL SEQUENCES IN SCHEMA elite TO elite_sync;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA elite TO elite_sync;
REVOKE ALL ON elite.usuario FROM elite_sync;
REVOKE ALL ON SEQUENCE elite.usuario_id_seq FROM elite_sync;

ALTER MATERIALIZED VIEW elite.mv_fluxo_diario        OWNER TO elite_sync;
ALTER MATERIALIZED VIEW elite.mv_aging_receber       OWNER TO elite_sync;
ALTER MATERIALIZED VIEW elite.mv_aging_pagar         OWNER TO elite_sync;
ALTER MATERIALIZED VIEW elite.mv_despesa_competencia OWNER TO elite_sync;
ALTER MATERIALIZED VIEW elite.mv_resumo_pessoa       OWNER TO elite_sync;
ALTER MATERIALIZED VIEW elite.mv_indicadores         OWNER TO elite_sync;

GRANT USAGE ON SCHEMA elite TO app_leitura;
GRANT SELECT ON ALL TABLES IN SCHEMA elite TO app_leitura;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA elite TO app_leitura;
GRANT INSERT (nome, email, senha_hash, perfil, ativo) ON elite.usuario TO app_leitura;
GRANT UPDATE (nome, email, senha_hash, perfil, ativo) ON elite.usuario TO app_leitura;
GRANT USAGE ON SEQUENCE elite.usuario_id_seq TO app_leitura;

REVOKE ALL ON elite.empresa FROM app_leitura;
GRANT SELECT (id, cnpj, nome, ativo, token_cifrado, token_final, token_atualizado_em,
              ultimo_teste_em, ultimo_teste_ok, ultimo_teste_mensagem, criado_em, atualizado_em)
    ON elite.empresa TO app_leitura;
GRANT INSERT (cnpj, nome, ativo, token_cifrado, token_final, token_atualizado_em,
              ultimo_teste_em, ultimo_teste_ok, ultimo_teste_mensagem, atualizado_em)
    ON elite.empresa TO app_leitura;
GRANT UPDATE (nome, ativo, token_cifrado, token_final, token_atualizado_em,
              ultimo_teste_em, ultimo_teste_ok, ultimo_teste_mensagem, atualizado_em)
    ON elite.empresa TO app_leitura;
GRANT USAGE ON SEQUENCE elite.empresa_id_seq TO app_leitura;

GRANT SELECT ON elite.mv_fluxo_diario, elite.mv_aging_receber, elite.mv_aging_pagar,
               elite.mv_despesa_competencia, elite.mv_resumo_pessoa, elite.mv_indicadores
    TO app_leitura;

ALTER DEFAULT PRIVILEGES IN SCHEMA elite GRANT SELECT ON TABLES TO app_leitura;
