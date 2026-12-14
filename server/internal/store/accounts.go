package store

import (
	"context"
	"crypto/rand"
	"encoding/base64"
	"errors"
	"fmt"
	"strings"
	"time"

	"github.com/jackc/pgx/v5"
	"github.com/jackc/pgx/v5/pgconn"
)

var (
	ErrEmailTaken     = errors.New("email already registered")
	ErrEmailOnlyOAuth = errors.New("email belongs to a Google/Apple account")
	ErrTokenInvalid   = errors.New("token invalid or expired")
)

// RegisterWithPassword создаёт аккаунт по почте и паролю и начисляет стартовые фишки.
func (s *Store) RegisterWithPassword(ctx context.Context, nickname, email, hash string, signupBonus int64) (Player, error) {
	email = strings.ToLower(strings.TrimSpace(email))
	tx, err := s.DB.Begin(ctx)
	if err != nil {
		return Player{}, err
	}
	defer tx.Rollback(ctx)

	// Если почта уже использована для входа через Google/Apple — подскажем войти так.
	var oauthOnly bool
	err = tx.QueryRow(ctx, `SELECT EXISTS(SELECT 1 FROM players WHERE lower(email) = $1 AND deleted_at IS NULL
		AND password_hash IS NULL AND (google_sub IS NOT NULL OR apple_sub IS NOT NULL))`, email).Scan(&oauthOnly)
	if err != nil {
		return Player{}, err
	}
	if oauthOnly {
		return Player{}, ErrEmailOnlyOAuth
	}

	var id int64
	err = tx.QueryRow(ctx, `INSERT INTO players (nickname, email, password_hash, last_login_at)
		VALUES ($1, $2, $3, now()) RETURNING id`, nickname, email, hash).Scan(&id)
	var pgErr *pgconn.PgError
	if errors.As(err, &pgErr) && pgErr.Code == "23505" { // unique_violation
		return Player{}, ErrEmailTaken
	}
	if err != nil {
		return Player{}, err
	}
	if signupBonus > 0 {
		if _, err := credit(ctx, tx, id, signupBonus, "signup_bonus", fmt.Sprintf("signup:%d", id)); err != nil {
			return Player{}, err
		}
	}
	p, err := scanPlayer(tx.QueryRow(ctx, `SELECT `+playerCols+` FROM players WHERE id = $1`, id))
	if err != nil {
		return Player{}, err
	}
	return p, tx.Commit(ctx)
}

// PasswordHashByEmail возвращает id и хеш пароля для входа.
func (s *Store) PasswordHashByEmail(ctx context.Context, email string) (int64, string, error) {
	var id int64
	var hash string
	err := s.DB.QueryRow(ctx, `SELECT id, password_hash FROM players
		WHERE lower(email) = lower($1) AND password_hash IS NOT NULL AND deleted_at IS NULL`, strings.TrimSpace(email)).Scan(&id, &hash)
	if errors.Is(err, pgx.ErrNoRows) {
		return 0, "", ErrNotFound
	}
	return id, hash, err
}

func (s *Store) PlayerIDByPasswordEmail(ctx context.Context, email string) (int64, error) {
	id, _, err := s.PasswordHashByEmail(ctx, email)
	return id, err
}

func (s *Store) TouchLogin(ctx context.Context, id int64) error {
	_, err := s.DB.Exec(ctx, `UPDATE players SET last_login_at = now() WHERE id = $1`, id)
	return err
}

// SetPassword меняет пароль и закрывает все сессии игрока (выход на всех устройствах).
func (s *Store) SetPassword(ctx context.Context, id int64, hash string) error {
	tx, err := s.DB.Begin(ctx)
	if err != nil {
		return err
	}
	defer tx.Rollback(ctx)
	if _, err := tx.Exec(ctx, `UPDATE players SET password_hash = $2 WHERE id = $1`, id, hash); err != nil {
		return err
	}
	if _, err := tx.Exec(ctx, `DELETE FROM sessions WHERE player_id = $1`, id); err != nil {
		return err
	}
	if _, err := tx.Exec(ctx, `UPDATE auth_tokens SET used_at = now() WHERE player_id = $1 AND purpose = 'reset_password' AND used_at IS NULL`, id); err != nil {
		return err
	}
	return tx.Commit(ctx)
}

func (s *Store) MarkEmailVerified(ctx context.Context, id int64) error {
	_, err := s.DB.Exec(ctx, `UPDATE players SET email_verified_at = COALESCE(email_verified_at, now()) WHERE id = $1`, id)
	return err
}

// ---------- Одноразовые ссылки ----------

func (s *Store) CreateAuthToken(ctx context.Context, playerID int64, purpose string, ttl time.Duration) (string, error) {
	raw := make([]byte, 32)
	if _, err := rand.Read(raw); err != nil {
		return "", err
	}
	token := base64.RawURLEncoding.EncodeToString(raw)
	_, err := s.DB.Exec(ctx, `INSERT INTO auth_tokens (token_hash, player_id, purpose, expires_at) VALUES ($1, $2, $3, $4)`,
		hashToken(token), playerID, purpose, time.Now().Add(ttl))
	return token, err
}

// ConsumeAuthToken проверяет ссылку и помечает её использованной (второй раз не сработает).
func (s *Store) ConsumeAuthToken(ctx context.Context, token, purpose string) (int64, error) {
	var id int64
	err := s.DB.QueryRow(ctx, `UPDATE auth_tokens SET used_at = now()
		WHERE token_hash = $1 AND purpose = $2 AND used_at IS NULL AND expires_at > now()
		RETURNING player_id`, hashToken(token), purpose).Scan(&id)
	if errors.Is(err, pgx.ErrNoRows) {
		return 0, ErrTokenInvalid
	}
	return id, err
}

// RecentTokenCount — сколько писем этого типа отправлено игроку за период (защита от спама).
func (s *Store) RecentTokenCount(ctx context.Context, playerID int64, purpose string, since time.Duration) (int, error) {
	var n int
	err := s.DB.QueryRow(ctx, `SELECT count(*) FROM auth_tokens WHERE player_id = $1 AND purpose = $2 AND created_at > $3`,
		playerID, purpose, time.Now().Add(-since)).Scan(&n)
	return n, err
}

// ---------- Рейтинг ----------

type LeaderRow struct {
	Rank      int    `json:"rank"`
	ID        int64  `json:"id"`
	Nickname  string `json:"nickname"`
	AvatarURL string `json:"avatarUrl"`
	Rating    int    `json:"rating"`
	Chips     int64  `json:"chips"`
}

// includeDev — показывать ли тестовые аккаунты (только при локальной разработке).
func (s *Store) Leaderboard(ctx context.Context, by string, limit int, includeDev bool) ([]LeaderRow, error) {
	order := "rating DESC, chips DESC, id"
	if by == "chips" {
		order = "chips DESC, rating DESC, id"
	}
	rows, err := s.DB.Query(ctx, `SELECT id, nickname, avatar_url, rating, chips FROM players
		WHERE deleted_at IS NULL AND ($2 OR dev_login IS NULL) ORDER BY `+order+` LIMIT $1`, limit, includeDev)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	out := []LeaderRow{}
	for rows.Next() {
		var r LeaderRow
		if err := rows.Scan(&r.ID, &r.Nickname, &r.AvatarURL, &r.Rating, &r.Chips); err != nil {
			return nil, err
		}
		r.Rank = len(out) + 1
		out = append(out, r)
	}
	return out, rows.Err()
}

// ---------- Поддержка ----------

func (s *Store) CreateSupportRequest(ctx context.Context, playerID *int64, name, email, topic, message string) (int64, error) {
	var id int64
	err := s.DB.QueryRow(ctx, `INSERT INTO support_requests (player_id, name, email, topic, message)
		VALUES ($1, $2, $3, $4, $5) RETURNING id`, playerID, name, email, topic, message).Scan(&id)
	return id, err
}
