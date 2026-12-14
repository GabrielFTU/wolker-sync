SET search_path TO elite, public;

CREATE TABLE elite.conta_pagar (
    uuid                    text            PRIMARY KEY,
    pessoa_uuid             text,
    pessoa_nome             text,
    descricao               text,
    numero_documento        text,
    parcela                 int,
    quantidade_parcela      int,
    parcela_descricao       text,
    forma_pagamento_uuid    text,
    forma_pagamento_nome    text,
    tipo                    text,
    status_parcela          text,
    data_emissao            date,
    data_vencimento         date,
    data_competencia        date,
    valor                   numeric(15,2),
    saldo                   numeric(15,2),
    conferido               char(1),
    previsao                char(1),
    raw                     jsonb           NOT NULL,
    sincronizado_em         timestamptz     NOT NULL DEFAULT now(),
    tipo_normalizado        text GENERATED ALWAYS AS (elite.fn_tipo_titulo(tipo)) STORED,
    status_normalizado      text GENERATED ALWAYS AS (elite.fn_status_titulo(status_parcela)) STORED
);

CREATE TABLE elite.conta_pagar_apropriacao (
    id                      serial          PRIMARY KEY,
    conta_pagar_uuid        text            NOT NULL REFERENCES elite.conta_pagar(uuid) ON DELETE CASCADE,
    conta_uuid              text,
    conta_descricao         text,
    valor                   numeric(15,2)
);

CREATE TABLE elite.conta_pagar_apropriacao_cc (
    id                      serial          PRIMARY KEY,
    apropriacao_id          int             NOT NULL REFERENCES elite.conta_pagar_apropriacao(id) ON DELETE CASCADE,
    centro_custo_uuid       text,
    centro_custo_descricao  text,
    valor                   numeric(15,2)
);

CREATE TABLE elite.conta_pagar_baixa (
    id                      serial          PRIMARY KEY,
    conta_pagar_uuid        text            NOT NULL REFERENCES elite.conta_pagar(uuid) ON DELETE CASCADE,
    sequencia               int             NOT NULL,
    data_baixa              date,
    valor_baixa             numeric(15,2),
    raw                     jsonb           NOT NULL,
    CONSTRAINT uq_conta_pagar_baixa UNIQUE (conta_pagar_uuid, sequencia)
);

CREATE TABLE elite.conta_receber (
    conta_uuid              text            PRIMARY KEY,
    id_nexus                bigint,
    pessoa_uuid             text,
    pessoa_nome             text,
    descricao_cobranca      text,
    numero_documento        text,
    parcela                 int,
    quantidade_parcela      int,
    parcela_descricao       text,
    forma_pagamento_uuid    text,
    forma_pagamento_nome    text,
    id_impressao            text,
    tipo                    text,
    status_parcela          text,
    data_emissao            date,
    data_vencimento         date,
    valor                   numeric(15,2),
    saldo                   numeric(15,2),
    raw                     jsonb           NOT NULL,
    sincronizado_em         timestamptz     NOT NULL DEFAULT now(),
    tipo_normalizado        text GENERATED ALWAYS AS (elite.fn_tipo_titulo(tipo)) STORED,
    status_normalizado      text GENERATED ALWAYS AS (elite.fn_status_titulo(status_parcela)) STORED
);

CREATE TABLE elite.conta_receber_baixa (
    id                      serial          PRIMARY KEY,
    conta_receber_uuid      text            NOT NULL REFERENCES elite.conta_receber(conta_uuid) ON DELETE CASCADE,
    sequencia               int             NOT NULL,
    baixa_uuid              text,
    data_baixa              date,
    valor_baixa             numeric(15,2),
    multa                   numeric(15,2),
    juros                   numeric(15,2),
    desconto                numeric(15,2),
    total                   numeric(15,2),
    raw                     jsonb           NOT NULL,
    CONSTRAINT uq_conta_receber_baixa UNIQUE (conta_receber_uuid, sequencia)
);

CREATE TABLE elite.sync_carga (
    endpoint                text            NOT NULL,
    mes                     date            NOT NULL,
    total_api               int,
    total_gravado           int,
    status                  text            NOT NULL DEFAULT 'pendente',
    erro                    text,
    atualizado_em           timestamptz     NOT NULL DEFAULT now(),
    CONSTRAINT pk_sync_carga PRIMARY KEY (endpoint, mes),
    CONSTRAINT ck_sync_carga_status CHECK (status IN ('pendente', 'ok', 'erro')),
    CONSTRAINT ck_sync_carga_mes CHECK (mes = date_trunc('month', mes)::date)
);

CREATE TABLE elite.sync_execucao (
    id                      serial          PRIMARY KEY,
    tipo                    text            NOT NULL,
    inicio                  timestamptz     NOT NULL DEFAULT now(),
    fim                     timestamptz,
    requisicoes             int             NOT NULL DEFAULT 0,
    inseridos               int             NOT NULL DEFAULT 0,
    atualizados             int             NOT NULL DEFAULT 0,
    status                  text            NOT NULL DEFAULT 'executando',
    erro                    text,
    CONSTRAINT ck_sync_execucao_tipo   CHECK (tipo IN ('carga_inicial', 'incremental', 'completa', 'teste')),
    CONSTRAINT ck_sync_execucao_status CHECK (status IN ('executando', 'ok', 'erro', 'cancelado'))
);

CREATE TABLE elite.sync_versao (
    id                      boolean         PRIMARY KEY DEFAULT true CHECK (id),
    versao                  bigint          NOT NULL DEFAULT 0,
    atualizado_em           timestamptz     NOT NULL DEFAULT now()
);
INSERT INTO elite.sync_versao (id, versao) VALUES (true, 0);

CREATE TABLE elite.usuario (
    id                      serial          PRIMARY KEY,
    nome                    text            NOT NULL,
    email                   text            NOT NULL,
    senha_hash              text            NOT NULL,
    perfil                  text            NOT NULL,
    ativo                   boolean         NOT NULL DEFAULT true,
    criado_em               timestamptz     NOT NULL DEFAULT now(),
    CONSTRAINT uq_usuario_email UNIQUE (email),
    CONSTRAINT ck_usuario_email_minusculo CHECK (email = lower(btrim(email))),
    CONSTRAINT ck_usuario_perfil CHECK (perfil IN ('admin', 'financeiro', 'leitura'))
);
