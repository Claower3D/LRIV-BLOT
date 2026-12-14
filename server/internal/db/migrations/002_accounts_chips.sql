-- Аккаунты: вход через Google / Apple, баланс фишек
ALTER TABLE players ADD COLUMN IF NOT EXISTS google_sub TEXT UNIQUE;
ALTER TABLE players ADD COLUMN IF NOT EXISTS apple_sub  TEXT UNIQUE;
ALTER TABLE players ADD COLUMN IF NOT EXISTS dev_login  TEXT UNIQUE; -- только для локальной разработки
ALTER TABLE players ADD COLUMN IF NOT EXISTS avatar_url TEXT NOT NULL DEFAULT '';
ALTER TABLE players ADD COLUMN IF NOT EXISTS chips      BIGINT NOT NULL DEFAULT 0 CHECK (chips >= 0);
ALTER TABLE players ADD COLUMN IF NOT EXISTS last_login_at TIMESTAMPTZ;
ALTER TABLE players DROP CONSTRAINT IF EXISTS players_email_key; -- одна почта может прийти и от Google, и от Apple

-- Сессии: в базе хранится только хеш токена
CREATE TABLE IF NOT EXISTS sessions (
    token_hash  BYTEA PRIMARY KEY,
    player_id   BIGINT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
    user_agent  TEXT NOT NULL DEFAULT '',
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
    expires_at  TIMESTAMPTZ NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_sessions_player ON sessions (player_id);

-- Журнал движения фишек: каждое изменение баланса — отдельная запись
CREATE TABLE IF NOT EXISTS chip_transactions (
    id            BIGSERIAL PRIMARY KEY,
    player_id     BIGINT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
    delta         BIGINT NOT NULL,
    balance_after BIGINT NOT NULL,
    reason        TEXT   NOT NULL,           -- signup_bonus | purchase | game_win | game_loss | admin
    ref           TEXT   UNIQUE,             -- защита от двойного начисления (например order:<id>)
    created_at    TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS idx_chip_tx_player ON chip_transactions (player_id, created_at DESC);

-- Заказы на покупку фишек
CREATE TABLE IF NOT EXISTS orders (
    id            BIGSERIAL PRIMARY KEY,
    player_id     BIGINT NOT NULL REFERENCES players(id) ON DELETE CASCADE,
    package_id    TEXT   NOT NULL,
    chips         BIGINT NOT NULL,
    amount_cents  INTEGER NOT NULL,
    currency      TEXT   NOT NULL,
    provider      TEXT   NOT NULL,           -- test | xsolla | stripe | ...
    provider_ref  TEXT,
    status        TEXT   NOT NULL DEFAULT 'pending', -- pending | paid | failed
    created_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
    paid_at       TIMESTAMPTZ
);
CREATE INDEX IF NOT EXISTS idx_orders_player ON orders (player_id, created_at DESC);
