package httpapi

import (
	"context"
	"encoding/json"
	"errors"
	"log/slog"
	"mime"
	"net/http"
	"strings"
	"time"
	"unicode/utf8"

	"github.com/lrivblot/server/internal/auth"
	"github.com/lrivblot/server/internal/mail"
	"github.com/lrivblot/server/internal/shop"
	"github.com/lrivblot/server/internal/store"
)

const (
	sessionCookie = "lriv_session"
	sessionTTL    = 60 * 24 * time.Hour
)

// Config — настройки входа и оплаты (из переменных окружения).
type Config struct {
	GoogleClientIDs  []string // первый — для веб-кнопки, остальные — Android/iOS
	AppleClientIDs   []string // первый — Services ID для сайта, остальные — bundle ID приложения
	AppleRedirectURI string
	DevLogin         bool   // тестовый вход без Google/Apple — только для локальной разработки
	PaymentsMode     string // test | off (позже: xsolla / stripe / ...)
	SignupBonus      int64
	CookieSecure     bool
	Dev              bool         // локальная разработка: ссылки из писем возвращаются в ответе
	PublicURL        string       // адрес сайта для ссылок в письмах
	Mail             *mail.Sender // SMTP; без настроек письма пишутся в лог
}

func (a *API) registerAccount(mux *http.ServeMux) {
	a.google = auth.NewGoogle(a.Cfg.GoogleClientIDs)
	a.apple = auth.NewApple(a.Cfg.AppleClientIDs)

	mux.HandleFunc("GET /api/config", a.publicConfig)
	mux.HandleFunc("POST /api/auth/google", a.jsonOnly(a.loginGoogle))
	mux.HandleFunc("POST /api/auth/apple", a.jsonOnly(a.loginApple))
	mux.HandleFunc("POST /api/auth/dev", a.jsonOnly(a.loginDev))
	mux.HandleFunc("POST /api/auth/logout", a.jsonOnly(a.logout))

	mux.HandleFunc("GET /api/me", a.requireAuth(a.me))
	mux.HandleFunc("PATCH /api/me", a.jsonOnly(a.requireAuth(a.updateMe)))
	mux.HandleFunc("GET /api/me/chips/history", a.requireAuth(a.chipHistory))

	mux.HandleFunc("GET /api/shop/packages", a.packages)
	mux.HandleFunc("POST /api/shop/checkout", a.jsonOnly(a.requireAuth(a.checkout)))
}

func (a *API) publicConfig(w http.ResponseWriter, r *http.Request) {
	first := func(s []string) string {
		if len(s) > 0 {
			return s[0]
		}
		return ""
	}
	writeJSON(w, http.StatusOK, map[string]any{
		"googleClientId":   first(a.Cfg.GoogleClientIDs),
		"appleClientId":    first(a.Cfg.AppleClientIDs),
		"appleRedirectUri": a.Cfg.AppleRedirectURI,
		"devLogin":         a.Cfg.DevLogin,
		"paymentsMode":     a.Cfg.PaymentsMode,
		"signupBonus":      a.Cfg.SignupBonus,
		"emailConfigured":  a.Cfg.Mail.Configured(),
		"db":               a.Store != nil,
	})
}

// ---------- Вход ----------

func (a *API) loginGoogle(w http.ResponseWriter, r *http.Request) {
	var req struct {
		Credential string `json:"credential"` // ID-токен от кнопки Google
	}
	if !decode(w, r, &req) {
		return
	}
	id, err := a.google.Verify(r.Context(), req.Credential)
	a.finishLogin(w, r, id, err)
}

func (a *API) loginApple(w http.ResponseWriter, r *http.Request) {
	var req struct {
		IDToken string `json:"idToken"`
		// Apple присылает имя только при самом первом входе — и только клиенту
		FirstName string `json:"firstName"`
		LastName  string `json:"lastName"`
	}
	if !decode(w, r, &req) {
		return
	}
	id, err := a.apple.Verify(r.Context(), req.IDToken)
	if err == nil && id.Name == "" {
		id.Name = strings.TrimSpace(req.FirstName + " " + req.LastName)
	}
	a.finishLogin(w, r, id, err)
}

func (a *API) loginDev(w http.ResponseWriter, r *http.Request) {
	if !a.Cfg.DevLogin {
		writeError(w, http.StatusNotFound, "Тестовый вход выключен")
		return
	}
	var req struct {
		Name string `json:"name"`
	}
	if !decode(w, r, &req) {
		return
	}
	name := strings.TrimSpace(req.Name)
	if name == "" || utf8.RuneCountInString(name) > 32 {
		writeError(w, http.StatusBadRequest, "Введите имя до 32 символов")
		return
	}
	a.finishLogin(w, r, store.Identity{Provider: "dev", Subject: strings.ToLower(name), Name: name}, nil)
}

func (a *API) finishLogin(w http.ResponseWriter, r *http.Request, id store.Identity, verifyErr error) {
	if a.Store == nil {
		writeError(w, http.StatusServiceUnavailable, "База данных не подключена")
		return
	}
	if errors.Is(verifyErr, auth.ErrNotConfigured) {
		writeError(w, http.StatusNotFound, "Этот способ входа ещё не настроен")
		return
	}
	if verifyErr != nil {
		slog.Warn("login token rejected", "err", verifyErr)
		writeError(w, http.StatusUnauthorized, "Не удалось подтвердить вход. Попробуйте ещё раз.")
		return
	}
	p, created, err := a.Store.LoginOrRegister(r.Context(), id, a.Cfg.SignupBonus)
	if err != nil {
		slog.Error("login", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось войти. Попробуйте позже.")
		return
	}
	token, exp, err := a.Store.CreateSession(r.Context(), p.ID, r.UserAgent(), sessionTTL)
	if err != nil {
		slog.Error("create session", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось войти. Попробуйте позже.")
		return
	}
	http.SetCookie(w, &http.Cookie{
		Name: sessionCookie, Value: token, Path: "/", Expires: exp,
		HttpOnly: true, Secure: a.Cfg.CookieSecure, SameSite: http.SameSiteLaxMode,
	})
	slog.Info("login", "player", p.ID, "provider", id.Provider, "new", created)
	// token — для мобильного приложения (заголовок Authorization: Bearer ...)
	writeJSON(w, http.StatusOK, map[string]any{"player": p, "created": created, "token": token})
}

func (a *API) logout(w http.ResponseWriter, r *http.Request) {
	if t := sessionToken(r); t != "" && a.Store != nil {
		_ = a.Store.DeleteSession(r.Context(), t)
	}
	http.SetCookie(w, &http.Cookie{Name: sessionCookie, Value: "", Path: "/", MaxAge: -1, HttpOnly: true, Secure: a.Cfg.CookieSecure, SameSite: http.SameSiteLaxMode})
	writeJSON(w, http.StatusOK, map[string]string{"status": "ok"})
}

// ---------- Профиль ----------

type ctxKey struct{}

func playerFrom(ctx context.Context) store.Player { return ctx.Value(ctxKey{}).(store.Player) }

func sessionToken(r *http.Request) string {
	if h := r.Header.Get("Authorization"); strings.HasPrefix(h, "Bearer ") {
		return strings.TrimPrefix(h, "Bearer ")
	}
	if c, err := r.Cookie(sessionCookie); err == nil {
		return c.Value
	}
	return ""
}

func (a *API) requireAuth(next http.HandlerFunc) http.HandlerFunc {
	return func(w http.ResponseWriter, r *http.Request) {
		if a.Store == nil {
			writeError(w, http.StatusServiceUnavailable, "База данных не подключена")
			return
		}
		t := sessionToken(r)
		if t == "" {
			writeError(w, http.StatusUnauthorized, "Войдите в аккаунт")
			return
		}
		p, err := a.Store.PlayerBySession(r.Context(), t)
		if errors.Is(err, store.ErrNotFound) {
			writeError(w, http.StatusUnauthorized, "Сессия истекла. Войдите снова.")
			return
		}
		if err != nil {
			slog.Error("session lookup", "err", err)
			writeError(w, http.StatusInternalServerError, "Ошибка сервера")
			return
		}
		next(w, r.WithContext(context.WithValue(r.Context(), ctxKey{}, p)))
	}
}

func (a *API) me(w http.ResponseWriter, r *http.Request) {
	writeJSON(w, http.StatusOK, playerFrom(r.Context()))
}

func (a *API) updateMe(w http.ResponseWriter, r *http.Request) {
	var req struct {
		Nickname string `json:"nickname"`
	}
	if !decode(w, r, &req) {
		return
	}
	nick := strings.TrimSpace(req.Nickname)
	if n := utf8.RuneCountInString(nick); n < 2 || n > 24 {
		writeError(w, http.StatusBadRequest, "Имя должно быть от 2 до 24 символов")
		return
	}
	p, err := a.Store.UpdateNickname(r.Context(), playerFrom(r.Context()).ID, nick)
	if err != nil {
		slog.Error("update nickname", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось сохранить имя")
		return
	}
	writeJSON(w, http.StatusOK, p)
}

func (a *API) chipHistory(w http.ResponseWriter, r *http.Request) {
	h, err := a.Store.ChipHistory(r.Context(), playerFrom(r.Context()).ID, 30)
	if err != nil {
		slog.Error("chip history", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось загрузить историю")
		return
	}
	writeJSON(w, http.StatusOK, h)
}

// ---------- Магазин ----------

func (a *API) packages(w http.ResponseWriter, r *http.Request) {
	writeJSON(w, http.StatusOK, map[string]any{"packages": shop.Packages, "mode": a.Cfg.PaymentsMode})
}

func (a *API) checkout(w http.ResponseWriter, r *http.Request) {
	var req struct {
		PackageID string `json:"packageId"`
	}
	if !decode(w, r, &req) {
		return
	}
	pkg, ok := shop.Find(req.PackageID)
	if !ok {
		writeError(w, http.StatusBadRequest, "Такого пакета нет")
		return
	}
	player := playerFrom(r.Context())

	switch a.Cfg.PaymentsMode {
	case "test":
		// Тестовый режим: заказ сразу считается оплаченным, деньги не списываются.
		order, err := a.Store.CreateOrder(r.Context(), player.ID, pkg.ID, pkg.Chips, pkg.AmountCents, pkg.Currency, "test")
		if err == nil {
			var balance int64
			balance, err = a.Store.MarkOrderPaid(r.Context(), order.ID, "test")
			if err == nil {
				writeJSON(w, http.StatusOK, map[string]any{"status": "paid", "orderId": order.ID, "chips": pkg.Chips, "balance": balance})
				return
			}
		}
		slog.Error("test checkout", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось провести покупку")
	default:
		// Здесь будет создание платежа у выбранной платёжки и редирект на её страницу.
		// Фишки начислит вебхук платёжки через Store.MarkOrderPaid.
		writeError(w, http.StatusServiceUnavailable, "Покупка фишек скоро станет доступна")
	}
}

// ---------- Вспомогательное ----------

// jsonOnly пропускает только запросы с JSON-телом. Браузер не может отправить
// такой запрос с чужого сайта без CORS-разрешения — это защита от CSRF.
func (a *API) jsonOnly(next http.HandlerFunc) http.HandlerFunc {
	return func(w http.ResponseWriter, r *http.Request) {
		mt, _, _ := mime.ParseMediaType(r.Header.Get("Content-Type"))
		if mt != "application/json" {
			writeError(w, http.StatusUnsupportedMediaType, "Ожидается JSON")
			return
		}
		next(w, r)
	}
}

func decode(w http.ResponseWriter, r *http.Request, v any) bool {
	r.Body = http.MaxBytesReader(w, r.Body, 16<<10)
	if err := json.NewDecoder(r.Body).Decode(v); err != nil {
		writeError(w, http.StatusBadRequest, "Некорректные данные")
		return false
	}
	return true
}
