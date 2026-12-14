-- Регистрация по почте и паролю
ALTER TABLE players ADD COLUMN IF NOT EXISTS password_hash     TEXT;
ALTER TABLE players ADD COLUMN IF NOT EXISTS email_verified_at TIMESTAMPTZ;
-- одна почта — один аккаунт с паролем (регистр букв не важен)
CREATE UNIQUE INDEX IF NOT EXISTS idx_players_password_email
    ON players (lower(email)) WHERE password_hash IS NOT NULL AND deleted_at IS NULL;

-- Одноразовые ссылки из писем: подтверждение почты и сброс пароля.
-- В базе только хеш — украденная база не даёт рабочих ссылок.
CREATE TABLE IF NOT EXISTS auth_tokens (
    token_hash  BYTEA PRIMARY KEY,
    player_id   BIGINT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
    purpose     TEXT   NOT NULL,             -- verify_email | reset_password
    expires_at  TIMESTAMPTZ NOT NULL,
    used_at     TIMESTAMPTZ,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS idx_auth_tokens_player ON auth_tokens (player_id, purpose);

-- Обращения в поддержку с сайта
CREATE TABLE IF NOT EXISTS support_requests (
    id          BIGSERIAL PRIMARY KEY,
    player_id   BIGINT REFERENCES players(id) ON DELETE SET NULL,
    name        TEXT NOT NULL,
    email       TEXT NOT NULL,
    topic       TEXT NOT NULL,
    message     TEXT NOT NULL,
    status      TEXT NOT NULL DEFAULT 'new',
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
