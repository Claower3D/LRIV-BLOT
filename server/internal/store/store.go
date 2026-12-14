// Package store — работа с игроками, сессиями, фишками и заказами в PostgreSQL.
package store

import (
	"context"
	"crypto/rand"
	"crypto/sha256"
	"encoding/base64"
	"errors"
	"fmt"
	"strings"
	"time"

	"github.com/jackc/pgx/v5"
	"github.com/jackc/pgx/v5/pgxpool"
)

var (
	ErrNotFound          = errors.New("not found")
	ErrInsufficientChips = errors.New("insufficient chips")
	ErrAlreadyApplied    = errors.New("already applied")
)

type Store struct{ DB *pgxpool.Pool }

type Player struct {
	ID            int64     `json:"id"`
	Nickname      string    `json:"nickname"`
	Email         string    `json:"email,omitempty"`
	AvatarURL     string    `json:"avatarUrl"`
	Chips         int64     `json:"chips"`
	Rating        int       `json:"rating"`
	Providers     []string  `json:"providers"`
	EmailVerified bool      `json:"emailVerified"`
	HasPassword   bool      `json:"hasPassword"`
	CreatedAt     time.Time `json:"createdAt"`
}

// Identity — то, что мы узнали о человеке от Google / Apple.
type Identity struct {
	Provider  string // google | apple | dev
	Subject   string // постоянный ID пользователя у провайдера
	Email     string
	Name      string
	AvatarURL string
}

const playerCols = `id, nickname, COALESCE(email, ''), avatar_url, chips, rating,
	google_sub IS NOT NULL, apple_sub IS NOT NULL, dev_login IS NOT NULL,
	password_hash IS NOT NULL, email_verified_at IS NOT NULL, created_at`

// те же колонки с префиксом таблицы — для запросов с JOIN
const playerColsP = `p.id, p.nickname, COALESCE(p.email, ''), p.avatar_url, p.chips, p.rating,
	p.google_sub IS NOT NULL, p.apple_sub IS NOT NULL, p.dev_login IS NOT NULL,
	p.password_hash IS NOT NULL, p.email_verified_at IS NOT NULL, p.created_at`

func scanPlayer(row pgx.Row) (Player, error) {
	var p Player
	var g, a, d bool
	if err := row.Scan(&p.ID, &p.Nickname, &p.Email, &p.AvatarURL, &p.Chips, &p.Rating, &g, &a, &d,
		&p.HasPassword, &p.EmailVerified, &p.CreatedAt); err != nil {
		if errors.Is(err, pgx.ErrNoRows) {
			return p, ErrNotFound
		}
		return p, err
	}
	p.Providers = []string{}
	if g {
		p.Providers = append(p.Providers, "google")
	}
	if a {
		p.Providers = append(p.Providers, "apple")
	}
	if d {
		p.Providers = append(p.Providers, "dev")
	}
	if p.HasPassword {
		p.Providers = append(p.Providers, "password")
	}
	// почта от Google/Apple уже подтверждена провайдером
	if g || a {
		p.EmailVerified = p.EmailVerified || p.Email != ""
	}
	return p, nil
}

func subjectColumn(provider string) (string, error) {
	switch provider {
	case "google":
		return "google_sub", nil
	case "apple":
		return "apple_sub", nil
	case "dev":
		return "dev_login", nil
	}
	return "", fmt.Errorf("unknown provider %q", provider)
}

// LoginOrRegister находит игрока по аккаунту провайдера или создаёт нового
// и начисляет ему стартовые фишки. created=true, если игрок новый.
func (s *Store) LoginOrRegister(ctx context.Context, id Identity, signupBonus int64) (p Player, created bool, err error) {
	col, err := subjectColumn(id.Provider)
	if err != nil {
		return p, false, err
	}
	tx, err := s.DB.Begin(ctx)
	if err != nil {
		return p, false, err
	}
	defer tx.Rollback(ctx)

	var playerID int64
	err = tx.QueryRow(ctx, `SELECT id FROM players WHERE `+col+` = $1 AND deleted_at IS NULL`, id.Subject).Scan(&playerID)
	switch {
	case err == nil:
		// Обновляем аватар/почту, если провайдер прислал новые
		_, err = tx.Exec(ctx, `UPDATE players SET last_login_at = now(),
			avatar_url = CASE WHEN $2 <> '' THEN $2 ELSE avatar_url END,
			email = COALESCE(NULLIF($3, ''), email)
			WHERE id = $1`, playerID, id.AvatarURL, id.Email)
		if err != nil {
			return p, false, err
		}
	case errors.Is(err, pgx.ErrNoRows):
		err = tx.QueryRow(ctx, `INSERT INTO players (nickname, email, avatar_url, `+col+`, last_login_at)
			VALUES ($1, NULLIF($2, ''), $3, $4, now()) RETURNING id`,
			nicknameFor(id), id.Email, id.AvatarURL, id.Subject).Scan(&playerID)
		if err != nil {
			return p, false, err
		}
		created = true
		if signupBonus > 0 {
			if _, err = credit(ctx, tx, playerID, signupBonus, "signup_bonus", fmt.Sprintf("signup:%d", playerID)); err != nil {
				return p, false, err
			}
		}
	default:
		return p, false, err
	}

	p, err = scanPlayer(tx.QueryRow(ctx, `SELECT `+playerCols+` FROM players WHERE id = $1`, playerID))
	if err != nil {
		return p, false, err
	}
	return p, created, tx.Commit(ctx)
}

func nicknameFor(id Identity) string {
	name := strings.TrimSpace(id.Name)
	if name == "" && id.Email != "" && !strings.Contains(id.Email, "privaterelay.appleid.com") {
		name = strings.SplitN(id.Email, "@", 2)[0]
	}
	if name == "" {
		b := make([]byte, 2)
		_, _ = rand.Read(b)
		name = fmt.Sprintf("Игрок %04d", (int(b[0])<<8|int(b[1]))%10000)
	}
	if r := []rune(name); len(r) > 32 {
		name = string(r[:32])
	}
	return name
}

func (s *Store) PlayerByID(ctx context.Context, id int64) (Player, error) {
	return scanPlayer(s.DB.QueryRow(ctx, `SELECT `+playerCols+` FROM players WHERE id = $1 AND deleted_at IS NULL`, id))
}

func (s *Store) UpdateNickname(ctx context.Context, id int64, nick string) (Player, error) {
	return scanPlayer(s.DB.QueryRow(ctx, `UPDATE players SET nickname = $2 WHERE id = $1 RETURNING `+playerCols, id, nick))
}

// ---------- Сессии ----------

func hashToken(t string) []byte { h := sha256.Sum256([]byte(t)); return h[:] }

func (s *Store) CreateSession(ctx context.Context, playerID int64, userAgent string, ttl time.Duration) (string, time.Time, error) {
	raw := make([]byte, 32)
	if _, err := rand.Read(raw); err != nil {
		return "", time.Time{}, err
	}
	token := base64.RawURLEncoding.EncodeToString(raw)
	exp := time.Now().Add(ttl)
	if len(userAgent) > 300 {
		userAgent = userAgent[:300]
	}
	_, err := s.DB.Exec(ctx, `INSERT INTO sessions (token_hash, player_id, user_agent, expires_at) VALUES ($1, $2, $3, $4)`,
		hashToken(token), playerID, userAgent, exp)
	return token, exp, err
}

func (s *Store) PlayerBySession(ctx context.Context, token string) (Player, error) {
	return scanPlayer(s.DB.QueryRow(ctx, `SELECT `+playerColsP+`
		FROM sessions s JOIN players p ON p.id = s.player_id
		WHERE s.token_hash = $1 AND s.expires_at > now() AND p.deleted_at IS NULL`, hashToken(token)))
}

func (s *Store) DeleteSession(ctx context.Context, token string) error {
	_, err := s.DB.Exec(ctx, `DELETE FROM sessions WHERE token_hash = $1`, hashToken(token))
	return err
}

// ---------- Фишки ----------

type ChipTx struct {
	ID           int64     `json:"id"`
	Delta        int64     `json:"delta"`
	BalanceAfter int64     `json:"balanceAfter"`
	Reason       string    `json:"reason"`
	CreatedAt    time.Time `json:"createdAt"`
}

// credit меняет баланс и пишет запись в журнал в рамках транзакции.
// ref уникален: повторный вызов с тем же ref вернёт ErrAlreadyApplied.
func credit(ctx context.Context, tx pgx.Tx, playerID, delta int64, reason, ref string) (int64, error) {
	var exists bool
	if err := tx.QueryRow(ctx, `SELECT EXISTS(SELECT 1 FROM chip_transactions WHERE ref = $1)`, ref).Scan(&exists); err != nil {
		return 0, err
	}
	if exists {
		return 0, ErrAlreadyApplied
	}
	var balance int64
	err := tx.QueryRow(ctx, `UPDATE players SET chips = chips + $2 WHERE id = $1 AND chips + $2 >= 0 RETURNING chips`, playerID, delta).Scan(&balance)
	if errors.Is(err, pgx.ErrNoRows) {
		return 0, ErrInsufficientChips
	}
	if err != nil {
		return 0, err
	}
	_, err = tx.Exec(ctx, `INSERT INTO chip_transactions (player_id, delta, balance_after, reason, ref) VALUES ($1, $2, $3, $4, $5)`,
		playerID, delta, balance, reason, ref)
	return balance, err
}

func (s *Store) ChipHistory(ctx context.Context, playerID int64, limit int) ([]ChipTx, error) {
	rows, err := s.DB.Query(ctx, `SELECT id, delta, balance_after, reason, created_at FROM chip_transactions
		WHERE player_id = $1 ORDER BY created_at DESC, id DESC LIMIT $2`, playerID, limit)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	out := []ChipTx{}
	for rows.Next() {
		var t ChipTx
		if err := rows.Scan(&t.ID, &t.Delta, &t.BalanceAfter, &t.Reason, &t.CreatedAt); err != nil {
			return nil, err
		}
		out = append(out, t)
	}
	return out, rows.Err()
}

// ---------- Заказы ----------

type Order struct {
	ID          int64  `json:"id"`
	PackageID   string `json:"packageId"`
	Chips       int64  `json:"chips"`
	AmountCents int    `json:"amountCents"`
	Currency    string `json:"currency"`
	Status      string `json:"status"`
}

func (s *Store) CreateOrder(ctx context.Context, playerID int64, packageID string, chips int64, amountCents int, currency, provider string) (Order, error) {
	o := Order{PackageID: packageID, Chips: chips, AmountCents: amountCents, Currency: currency, Status: "pending"}
	err := s.DB.QueryRow(ctx, `INSERT INTO orders (player_id, package_id, chips, amount_cents, currency, provider)
		VALUES ($1, $2, $3, $4, $5, $6) RETURNING id`, playerID, packageID, chips, amountCents, currency, provider).Scan(&o.ID)
	return o, err
}

// AdjustChips меняет баланс игрока одной транзакцией (ставки за столом).
// ref уникален: повтор с тем же ref не применится второй раз.
func (s *Store) AdjustChips(ctx context.Context, playerID, delta int64, reason, ref string) (int64, error) {
	tx, err := s.DB.Begin(ctx)
	if err != nil {
		return 0, err
	}
	defer tx.Rollback(ctx)
	balance, err := credit(ctx, tx, playerID, delta, reason, ref)
	if err != nil {
		return 0, err
	}
	return balance, tx.Commit(ctx)
}

// MarkOrderPaid помечает заказ оплаченным и начисляет фишки. Безопасно вызывать
// повторно (например, при повторном вебхуке платёжки): фишки начислятся один раз.
func (s *Store) MarkOrderPaid(ctx context.Context, orderID int64, providerRef string) (balance int64, err error) {
	tx, err := s.DB.Begin(ctx)
	if err != nil {
		return 0, err
	}
	defer tx.Rollback(ctx)

	var playerID, chips int64
	err = tx.QueryRow(ctx, `UPDATE orders SET status = 'paid', paid_at = now(), provider_ref = $2
		WHERE id = $1 AND status = 'pending' RETURNING player_id, chips`, orderID, providerRef).Scan(&playerID, &chips)
	if errors.Is(err, pgx.ErrNoRows) {
		return 0, ErrAlreadyApplied
	}
	if err != nil {
		return 0, err
	}
	balance, err = credit(ctx, tx, playerID, chips, "purchase", fmt.Sprintf("order:%d", orderID))
	if err != nil {
		return 0, err
	}
	return balance, tx.Commit(ctx)
}
