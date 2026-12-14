// LRIV BLOT — Go-сервер: сайт + API (позже — игровой сервер по WebSocket).
package main

import (
	"context"
	"errors"
	"log/slog"
	"net/http"
	"os"
	"os/signal"
	"strconv"
	"strings"
	"syscall"
	"time"

	"github.com/jackc/pgx/v5/pgxpool"
	"github.com/lrivblot/server/internal/db"
	"github.com/lrivblot/server/internal/httpapi"
	"github.com/lrivblot/server/internal/mail"
	"github.com/lrivblot/server/internal/web"
)

func main() {
	slog.SetDefault(slog.New(slog.NewJSONHandler(os.Stdout, nil)))

	port := env("PORT", "8080") // Railway сам задаёт PORT
	staticDir := env("STATIC_DIR", "../web/dist")
	dbURL := os.Getenv("DATABASE_URL") // Railway: ${{Postgres.DATABASE_URL}}
	dev := os.Getenv("APP_ENV") == "dev"

	ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
	defer stop()

	// Локальная разработка без установленного PostgreSQL
	if dbURL == "" && os.Getenv("EMBEDDED_DB") == "true" {
		slog.Info("starting embedded PostgreSQL (first run downloads it, ~1 min)")
		url, stopDB, err := db.StartEmbedded(env("EMBEDDED_DB_DIR", ".localdb"), 5439, os.Stderr)
		if err != nil {
			slog.Error("embedded PostgreSQL failed", "err", err)
			os.Exit(1)
		}
		defer stopDB()
		dbURL = url
	}

	var pool *pgxpool.Pool
	if dbURL == "" {
		slog.Warn("DATABASE_URL is empty — running without database")
	} else {
		var err error
		pool, err = db.Connect(ctx, dbURL)
		if err != nil {
			slog.Error("database connection failed", "err", err)
			os.Exit(1)
		}
		defer pool.Close()
		if err := db.Migrate(ctx, pool); err != nil {
			slog.Error("migrations failed", "err", err)
			os.Exit(1)
		}
		slog.Info("database ready")
	}

	mux := http.NewServeMux()
	cfg := httpapi.Config{
		GoogleClientIDs:  list(os.Getenv("GOOGLE_CLIENT_IDS")),
		AppleClientIDs:   list(os.Getenv("APPLE_CLIENT_IDS")),
		AppleRedirectURI: os.Getenv("APPLE_REDIRECT_URI"),
		DevLogin:         os.Getenv("DEV_LOGIN") == "true",
		PaymentsMode:     env("PAYMENTS_MODE", "off"),
		SignupBonus:      int64(envInt("SIGNUP_BONUS", 5000)),
		CookieSecure:     !dev,
		Dev:              dev,
		PublicURL:        strings.TrimRight(env("PUBLIC_URL", "http://localhost:5173"), "/"),
		Mail: &mail.Sender{
			Host: os.Getenv("SMTP_HOST"), Port: env("SMTP_PORT", "587"),
			User: os.Getenv("SMTP_USER"), Pass: os.Getenv("SMTP_PASS"), From: os.Getenv("MAIL_FROM"),
		},
	}
	if cfg.DevLogin && !dev {
		slog.Warn("DEV_LOGIN is enabled outside APP_ENV=dev — anyone can log in as anyone!")
	}
	slog.Info("auth config", "google", len(cfg.GoogleClientIDs) > 0, "apple", len(cfg.AppleClientIDs) > 0,
		"devLogin", cfg.DevLogin, "mail", cfg.Mail.Configured(), "payments", cfg.PaymentsMode, "signupBonus", cfg.SignupBonus)
	httpapi.New(pool, cfg).Register(mux)
	mux.Handle("/", web.SPA(staticDir))

	srv := &http.Server{
		Addr:              ":" + port,
		Handler:           securityHeaders(mux),
		ReadHeaderTimeout: 10 * time.Second,
		ReadTimeout:       30 * time.Second,
		WriteTimeout:      30 * time.Second,
		IdleTimeout:       120 * time.Second,
	}

	go func() {
		slog.Info("server started", "port", port, "static", staticDir)
		if err := srv.ListenAndServe(); err != nil && !errors.Is(err, http.ErrServerClosed) {
			slog.Error("server error", "err", err)
			os.Exit(1)
		}
	}()

	<-ctx.Done()
	slog.Info("shutting down")
	shutdownCtx, cancel := context.WithTimeout(context.Background(), 15*time.Second)
	defer cancel()
	_ = srv.Shutdown(shutdownCtx)
}

func list(s string) []string {
	var out []string
	for _, p := range strings.Split(s, ",") {
		if p = strings.TrimSpace(p); p != "" {
			out = append(out, p)
		}
	}
	return out
}

func envInt(key string, def int) int {
	if v, err := strconv.Atoi(os.Getenv(key)); err == nil {
		return v
	}
	return def
}

func securityHeaders(next http.Handler) http.Handler {
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		h := w.Header()
		h.Set("X-Content-Type-Options", "nosniff")
		h.Set("X-Frame-Options", "DENY")
		h.Set("Referrer-Policy", "strict-origin-when-cross-origin")
		next.ServeHTTP(w, r)
	})
}

func env(key, def string) string {
	if v := os.Getenv(key); v != "" {
		return v
	}
	return def
}
