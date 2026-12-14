SET search_path TO elite, public;

CREATE OR REPLACE FUNCTION elite.fn_hoje()
RETURNS date
LANGUAGE sql STABLE PARALLEL SAFE
AS $$ SELECT (now() AT TIME ZONE 'America/Sao_Paulo')::date $$;

CREATE OR REPLACE FUNCTION elite.fn_texto_compacto(p text)
RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE
AS $$
    SELECT regexp_replace(
               upper(translate(p,
                   'áàâãäéèêëíìîïóòôõöúùûüçÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇ',
                   'aaaaaeeeeiiiiooooouuuucAAAAAEEEEIIIIOOOOOUUUUC')),
               '[^A-Z0-9]', '', 'g')
$$;

CREATE OR REPLACE FUNCTION elite.fn_tipo_titulo(p text)
RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE
AS $$
    SELECT CASE elite.fn_texto_compacto(p)
        WHEN 'M'                         THEN 'MANUAL'
        WHEN 'MANUAL'                    THEN 'MANUAL'
        WHEN 'D'                         THEN 'DOCUMENTO_FISCAL'
        WHEN 'DOCUMENTOFISCAL'           THEN 'DOCUMENTO_FISCAL'
        WHEN 'N'                         THEN 'NOTA_CREDITO'
        WHEN 'NOTADECREDITO'             THEN 'NOTA_CREDITO'
        WHEN 'NOTACREDITO'               THEN 'NOTA_CREDITO'
        WHEN 'R'                         THEN 'RENEGOCIACAO'
        WHEN 'RENEGOCIACAO'              THEN 'RENEGOCIACAO'
        WHEN 'A'                         THEN 'ANTECIPACAO'
        WHEN 'ANTECIPACAODERECEBIVEIS'   THEN 'ANTECIPACAO'
        WHEN 'ANTECIPACAORECEBIVEIS'     THEN 'ANTECIPACAO'
        WHEN 'ANTECIPACAO'               THEN 'ANTECIPACAO'
        WHEN 'B'                         THEN 'ADIANTAMENTO'
        WHEN 'ADIANTAMENTO'              THEN 'ADIANTAMENTO'
        WHEN 'C'                         THEN 'CREDENCIADORA'
        WHEN 'CREDENCIADORA'             THEN 'CREDENCIADORA'
        ELSE 'OUTRO'
    END
$$;

CREATE OR REPLACE FUNCTION elite.fn_status_titulo(p text)
RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE
AS $$
    SELECT CASE elite.fn_texto_compacto(p)
        WHEN 'A'           THEN 'ABERTA'
        WHEN 'ABERTA'      THEN 'ABERTA'
        WHEN 'P'           THEN 'PARCIAL'
        WHEN 'PARCIAL'     THEN 'PARCIAL'
        WHEN 'B'           THEN 'BAIXADA'
        WHEN 'BAIXADA'     THEN 'BAIXADA'
        WHEN 'C'           THEN 'CANCELADA'
        WHEN 'CANCELADA'   THEN 'CANCELADA'
        WHEN 'R'           THEN 'RENEGOCIADA'
        WHEN 'RENEGOCIADA' THEN 'RENEGOCIADA'
        WHEN 'E'           THEN 'REALIZADO'
        WHEN 'REALIZADO'   THEN 'REALIZADO'
        ELSE 'OUTRO'
    END
$$;
