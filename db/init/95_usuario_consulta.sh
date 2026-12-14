#!/bin/bash
set -euo pipefail

if [ -z "${CONSULTA_DB_PASSWORD:-}" ]; then
    echo "CONSULTA_DB_PASSWORD vazio: usuário de consulta não criado."
else

psql -v ON_ERROR_STOP=1 \
     --username "$POSTGRES_USER" \
     --dbname "$POSTGRES_DB" <<'EOSQL'
SET pg_stat_statements.track_utility = off;
SET log_statement = 'none';
\getenv senha_consulta CONSULTA_DB_PASSWORD

SELECT format('CREATE ROLE consulta LOGIN PASSWORD %L', :'senha_consulta')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'consulta') \gexec

ALTER ROLE consulta PASSWORD :'senha_consulta';
\unset senha_consulta

ALTER ROLE consulta CONNECTION LIMIT 5;
ALTER ROLE consulta SET default_transaction_read_only TO on;
ALTER ROLE consulta SET statement_timeout TO '120s';
ALTER ROLE consulta SET idle_in_transaction_session_timeout TO '10min';
ALTER ROLE consulta SET timezone TO 'America/Sao_Paulo';

SELECT format('GRANT CONNECT ON DATABASE %I TO consulta', current_database()) \gexec

GRANT USAGE ON SCHEMA elite TO consulta;
GRANT SELECT ON ALL TABLES IN SCHEMA elite TO consulta;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA elite TO consulta;

REVOKE ALL ON elite.usuario FROM consulta;
REVOKE ALL ON elite.empresa FROM consulta;
GRANT SELECT (id, cnpj, nome, ativo, token_final, token_atualizado_em,
              ultimo_teste_em, ultimo_teste_ok, ultimo_teste_mensagem, criado_em, atualizado_em)
    ON elite.empresa TO consulta;

ALTER DEFAULT PRIVILEGES IN SCHEMA elite GRANT SELECT ON TABLES TO consulta;
EOSQL

echo "Usuário de consulta pronto."
fi
