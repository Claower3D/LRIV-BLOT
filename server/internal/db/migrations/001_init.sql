-- Игроки (будут использоваться мобильным приложением)
CREATE TABLE IF NOT EXISTS players (
    id          BIGSERIAL PRIMARY KEY,
    nickname    TEXT        NOT NULL,
    email       TEXT        UNIQUE,
    rating      INTEGER     NOT NULL DEFAULT 1000,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    deleted_at  TIMESTAMPTZ
);

-- Заявки на удаление аккаунта с сайта (требование Google Play)
CREATE TABLE IF NOT EXISTS account_deletion_requests (
    id          BIGSERIAL PRIMARY KEY,
    player_ref  TEXT        NOT NULL,
    email       TEXT        NOT NULL,
    reason      TEXT        NOT NULL DEFAULT '',
    status      TEXT        NOT NULL DEFAULT 'new', -- new | confirmed | done | rejected
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS idx_deletion_status ON account_deletion_requests (status, created_at);
