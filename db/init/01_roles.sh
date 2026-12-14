#!/bin/bash
set -euo pipefail

: "${ELITE_SYNC_DB_PASSWORD:?Defina ELITE_SYNC_DB_PASSWORD no .env}"
: "${APP_LEITURA_DB_PASSWORD:?Defina APP_LEITURA_DB_PASSWORD no .env}"

psql -v ON_ERROR_STOP=1 \
     --username "$POSTGRES_USER" \
     --dbname "$POSTGRES_DB" <<'EOSQL'
SET pg_stat_statements.track_utility = off;
SET log_statement = 'none';
\getenv senha_sync ELITE_SYNC_DB_PASSWORD
\getenv senha_app APP_LEITURA_DB_PASSWORD

SELECT format('CREATE ROLE elite_sync LOGIN PASSWORD %L', :'senha_sync')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'elite_sync') \gexec

SELECT format('CREATE ROLE app_leitura LOGIN PASSWORD %L', :'senha_app')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'app_leitura') \gexec

ALTER ROLE elite_sync  PASSWORD :'senha_sync';
ALTER ROLE app_leitura PASSWORD :'senha_app';

\unset senha_sync
\unset senha_app

ALTER ROLE elite_sync  SET timezone TO 'America/Sao_Paulo';
ALTER ROLE app_leitura SET timezone TO 'America/Sao_Paulo';

ALTER ROLE app_leitura SET statement_timeout TO '30s';
ALTER ROLE elite_sync  SET lock_timeout TO '60s';
EOSQL
