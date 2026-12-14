// Package httpapi — HTTP API сайта (и позже мобильного приложения).
package httpapi

import (
	"context"
	"encoding/json"
	"log/slog"
	"net"
	"net/http"
	"net/mail"
	"strings"
	"sync"
	"time"
	"unicode/utf8"

	"github.com/jackc/pgx/v5/pgxpool"

	"github.com/lrivblot/server/internal/auth"
	"github.com/lrivblot/server/internal/store"
)

type API struct {
	DB    *pgxpool.Pool // может быть nil, если база не настроена
	Store *store.Store  // nil вместе с DB
	Cfg   Config

	limiter      *rateLimiter
	authLimiter  *rateLimiter // регистрация / вход / сброс — по IP
	loginLimiter *rateLimiter // попытки входа — по почте
	google       *auth.Verifier
	apple        *auth.Verifier
}

func New(db *pgxpool.Pool, cfg Config) *API {
	a := &API{DB: db, Cfg: cfg, limiter: newRateLimiter(5, time.Hour),
		authLimiter: newRateLimiter(20, time.Hour), loginLimiter: newRateLimiter(8, 15*time.Minute)}
	if db != nil {
		a.Store = &store.Store{DB: db}
	}
	return a
}

// Register подключает маршруты /api/... к mux.
func (a *API) Register(mux *http.ServeMux) {
	mux.HandleFunc("GET /api/health", a.health)
	mux.HandleFunc("POST /api/account-deletion", a.accountDeletion)
	a.registerAccount(mux)
	a.registerPassword(mux)
	mux.HandleFunc("GET /ws/game", a.gameSocket)
}

func (a *API) health(w http.ResponseWriter, r *http.Request) {
	dbStatus := "not_configured"
	if a.DB != nil {
		ctx, cancel := context.WithTimeout(r.Context(), 2*time.Second)
		defer cancel()
		if err := a.DB.Ping(ctx); err != nil {
			dbStatus = "down"
		} else {
			dbStatus = "ok"
		}
	}
	writeJSON(w, http.StatusOK, map[string]string{"status": "ok", "db": dbStatus})
}

type deletionRequest struct {
	PlayerID string `json:"playerId"`
	Email    string `json:"email"`
	Reason   string `json:"reason"`
}

func (a *API) accountDeletion(w http.ResponseWriter, r *http.Request) {
	if !a.limiter.allow(clientIP(r)) {
		writeError(w, http.StatusTooManyRequests, "Слишком много заявок. Попробуйте позже.")
		return
	}

	var req deletionRequest
	r.Body = http.MaxBytesReader(w, r.Body, 8<<10)
	if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
		writeError(w, http.StatusBadRequest, "Некорректные данные")
		return
	}
	req.PlayerID = strings.TrimSpace(req.PlayerID)
	req.Email = strings.TrimSpace(req.Email)
	req.Reason = strings.TrimSpace(req.Reason)

	switch {
	case req.PlayerID == "" || utf8.RuneCountInString(req.PlayerID) > 64:
		writeError(w, http.StatusBadRequest, "Укажите ID игрока или игровое имя")
		return
	case !validEmail(req.Email):
		writeError(w, http.StatusBadRequest, "Укажите корректную почту")
		return
	case utf8.RuneCountInString(req.Reason) > 1000:
		writeError(w, http.StatusBadRequest, "Причина слишком длинная")
		return
	}

	if a.DB == nil {
		slog.Warn("account deletion request received but DB is not configured", "player", req.PlayerID)
		writeError(w, http.StatusServiceUnavailable, "Сервис временно недоступен. Напишите нам на почту поддержки.")
		return
	}

	ctx, cancel := context.WithTimeout(r.Context(), 5*time.Second)
	defer cancel()
	_, err := a.DB.Exec(ctx,
		`INSERT INTO account_deletion_requests (player_ref, email, reason) VALUES ($1, $2, $3)`,
		req.PlayerID, req.Email, req.Reason)
	if err != nil {
		slog.Error("save deletion request", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось сохранить заявку. Попробуйте позже.")
		return
	}
	slog.Info("account deletion request saved", "player", req.PlayerID)
	writeJSON(w, http.StatusCreated, map[string]string{"status": "accepted"})
}

func validEmail(s string) bool {
	if len(s) == 0 || len(s) > 254 {
		return false
	}
	addr, err := mail.ParseAddress(s)
	return err == nil && addr.Address == s
}

func writeJSON(w http.ResponseWriter, code int, v any) {
	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	w.WriteHeader(code)
	_ = json.NewEncoder(w).Encode(v)
}

func writeError(w http.ResponseWriter, code int, msg string) {
	writeJSON(w, code, map[string]string{"error": msg})
}

// clientIP берёт адрес клиента с учётом прокси Railway (X-Forwarded-For).
func clientIP(r *http.Request) string {
	if xff := r.Header.Get("X-Forwarded-For"); xff != "" {
		return strings.TrimSpace(strings.Split(xff, ",")[0])
	}
	host, _, err := net.SplitHostPort(r.RemoteAddr)
	if err != nil {
		return r.RemoteAddr
	}
	return host
}

// rateLimiter — простое ограничение: не больше n запросов с одного IP за окно.
type rateLimiter struct {
	mu     sync.Mutex
	n      int
	window time.Duration
	hits   map[string][]time.Time
}

func newRateLimiter(n int, window time.Duration) *rateLimiter {
	return &rateLimiter{n: n, window: window, hits: map[string][]time.Time{}}
}

func (l *rateLimiter) allow(key string) bool {
	l.mu.Lock()
	defer l.mu.Unlock()
	now := time.Now()
	cutoff := now.Add(-l.window)
	recent := l.hits[key][:0]
	for _, t := range l.hits[key] {
		if t.After(cutoff) {
			recent = append(recent, t)
		}
	}
	if len(recent) >= l.n {
		l.hits[key] = recent
		return false
	}
	l.hits[key] = append(recent, now)
	if len(l.hits) > 10000 { // защита от разрастания памяти
		l.hits = map[string][]time.Time{}
	}
	return true
}
