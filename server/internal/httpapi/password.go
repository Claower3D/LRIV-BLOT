package httpapi

import (
	"context"
	"errors"
	"fmt"
	"log/slog"
	"net/http"
	"net/mail"
	"strings"
	"time"
	"unicode"
	"unicode/utf8"

	"github.com/lrivblot/server/internal/password"
	"github.com/lrivblot/server/internal/store"
)

const (
	verifyTTL = 48 * time.Hour
	resetTTL  = time.Hour
)

func (a *API) registerPassword(mux *http.ServeMux) {
	mux.HandleFunc("POST /api/auth/register", a.jsonOnly(a.register))
	mux.HandleFunc("POST /api/auth/login", a.jsonOnly(a.passwordLogin))
	mux.HandleFunc("POST /api/auth/verify-email", a.jsonOnly(a.verifyEmail))
	mux.HandleFunc("POST /api/auth/resend-verification", a.jsonOnly(a.requireAuth(a.resendVerification)))
	mux.HandleFunc("POST /api/auth/forgot-password", a.jsonOnly(a.forgotPassword))
	mux.HandleFunc("POST /api/auth/reset-password", a.jsonOnly(a.resetPassword))
	mux.HandleFunc("POST /api/me/password", a.jsonOnly(a.requireAuth(a.changePassword)))
	mux.HandleFunc("GET /api/leaderboard", a.leaderboard)
	mux.HandleFunc("POST /api/support", a.jsonOnly(a.support))
}

// ---------- Проверки ----------

func normEmail(s string) (string, bool) {
	s = strings.ToLower(strings.TrimSpace(s))
	if len(s) > 254 {
		return "", false
	}
	addr, err := mail.ParseAddress(s)
	if err != nil || addr.Address != s || !strings.Contains(s[strings.LastIndex(s, "@"):], ".") {
		return "", false
	}
	return s, true
}

func checkNickname(n string) (string, string) {
	n = strings.Join(strings.Fields(n), " ")
	if c := utf8.RuneCountInString(n); c < 2 || c > 24 {
		return "", "Имя в игре — от 2 до 24 символов"
	}
	for _, r := range n {
		if !(unicode.IsLetter(r) || unicode.IsDigit(r) || r == ' ' || r == '_' || r == '-' || r == '.') {
			return "", "В имени можно использовать буквы, цифры, пробел, _ - ."
		}
	}
	return n, ""
}

func checkPassword(pw, email string) string {
	n := utf8.RuneCountInString(pw)
	switch {
	case n < 8:
		return "Пароль — минимум 8 символов"
	case n > 128:
		return "Пароль слишком длинный"
	case email != "" && strings.EqualFold(pw, email):
		return "Пароль не должен совпадать с почтой"
	}
	var letter, digit bool
	for _, r := range pw {
		letter = letter || unicode.IsLetter(r)
		digit = digit || unicode.IsDigit(r)
	}
	if !letter || !digit {
		return "В пароле нужны и буквы, и цифры"
	}
	return ""
}

// ---------- Регистрация и вход ----------

func (a *API) register(w http.ResponseWriter, r *http.Request) {
	if !a.authLimiter.allow("reg:" + clientIP(r)) {
		writeError(w, http.StatusTooManyRequests, "Слишком много попыток. Попробуйте через час.")
		return
	}
	var req struct {
		Nickname string `json:"nickname"`
		Email    string `json:"email"`
		Password string `json:"password"`
		Accept   bool   `json:"acceptTerms"`
	}
	if !decode(w, r, &req) {
		return
	}
	nick, msg := checkNickname(req.Nickname)
	if msg != "" {
		writeFieldError(w, "nickname", msg)
		return
	}
	email, ok := normEmail(req.Email)
	if !ok {
		writeFieldError(w, "email", "Проверьте адрес почты")
		return
	}
	if msg := checkPassword(req.Password, email); msg != "" {
		writeFieldError(w, "password", msg)
		return
	}
	if !req.Accept {
		writeFieldError(w, "acceptTerms", "Нужно принять условия использования")
		return
	}
	if a.Store == nil {
		writeError(w, http.StatusServiceUnavailable, "База данных не подключена")
		return
	}
	hash, err := password.Hash(req.Password)
	if err != nil {
		writeError(w, http.StatusInternalServerError, "Ошибка сервера")
		return
	}
	p, err := a.Store.RegisterWithPassword(r.Context(), nick, email, hash, a.Cfg.SignupBonus)
	switch {
	case errors.Is(err, store.ErrEmailTaken):
		writeFieldError(w, "email", "Эта почта уже зарегистрирована. Войдите или восстановите пароль.")
		return
	case errors.Is(err, store.ErrEmailOnlyOAuth):
		writeFieldError(w, "email", "Эта почта уже привязана ко входу через Google или Apple — войдите через них.")
		return
	case err != nil:
		slog.Error("register", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось создать аккаунт. Попробуйте позже.")
		return
	}
	devLink := a.sendVerification(r.Context(), p)
	a.startSession(w, r, p, true, map[string]any{"devLink": devLink})
}

func (a *API) passwordLogin(w http.ResponseWriter, r *http.Request) {
	var req struct {
		Email    string `json:"email"`
		Password string `json:"password"`
	}
	if !decode(w, r, &req) {
		return
	}
	email := strings.ToLower(strings.TrimSpace(req.Email))
	// ограничение и по адресу клиента, и по почте — против перебора паролей
	if !a.authLimiter.allow("login-ip:"+clientIP(r)) || !a.loginLimiter.allow("login:"+email) {
		writeError(w, http.StatusTooManyRequests, "Слишком много попыток входа. Подождите 15 минут.")
		return
	}
	if a.Store == nil {
		writeError(w, http.StatusServiceUnavailable, "База данных не подключена")
		return
	}
	id, hash, err := a.Store.PasswordHashByEmail(r.Context(), email)
	if errors.Is(err, store.ErrNotFound) {
		password.VerifyDummy(req.Password)
		writeError(w, http.StatusUnauthorized, "Неверная почта или пароль")
		return
	}
	if err != nil {
		slog.Error("login lookup", "err", err)
		writeError(w, http.StatusInternalServerError, "Ошибка сервера")
		return
	}
	if ok, _ := password.Verify(req.Password, hash); !ok {
		writeError(w, http.StatusUnauthorized, "Неверная почта или пароль")
		return
	}
	_ = a.Store.TouchLogin(r.Context(), id)
	p, err := a.Store.PlayerByID(r.Context(), id)
	if err != nil {
		writeError(w, http.StatusInternalServerError, "Ошибка сервера")
		return
	}
	a.startSession(w, r, p, false, nil)
}

// startSession ставит cookie и отвечает данными игрока (общая часть всех способов входа).
func (a *API) startSession(w http.ResponseWriter, r *http.Request, p store.Player, created bool, extra map[string]any) {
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
	resp := map[string]any{"player": p, "created": created, "token": token}
	for k, v := range extra {
		if v != "" && v != nil {
			resp[k] = v
		}
	}
	writeJSON(w, http.StatusOK, resp)
}

// ---------- Подтверждение почты ----------

// sendVerification отправляет письмо. В режиме разработки возвращает ссылку,
// чтобы её можно было открыть без настоящей почты.
func (a *API) sendVerification(ctx context.Context, p store.Player) string {
	token, err := a.Store.CreateAuthToken(ctx, p.ID, "verify_email", verifyTTL)
	if err != nil {
		slog.Error("verify token", "err", err)
		return ""
	}
	link := a.Cfg.PublicURL + "/verify-email?token=" + token
	body := fmt.Sprintf("Здравствуйте, %s!\n\nПодтвердите почту для аккаунта LRIV BLOT:\n%s\n\nСсылка действует 48 часов. Если вы не регистрировались — просто удалите это письмо.\n\nКоманда LRIV BLOT", p.Nickname, link)
	if err := a.Cfg.Mail.Send(p.Email, "Подтвердите почту — LRIV BLOT", body); err != nil {
		slog.Error("send verification", "err", err)
	}
	if a.Cfg.Dev {
		return link
	}
	return ""
}

func (a *API) verifyEmail(w http.ResponseWriter, r *http.Request) {
	var req struct {
		Token string `json:"token"`
	}
	if !decode(w, r, &req) || a.Store == nil {
		return
	}
	id, err := a.Store.ConsumeAuthToken(r.Context(), req.Token, "verify_email")
	if err != nil {
		writeError(w, http.StatusBadRequest, "Ссылка устарела или уже использована. Запросите новую в профиле.")
		return
	}
	if err := a.Store.MarkEmailVerified(r.Context(), id); err != nil {
		writeError(w, http.StatusInternalServerError, "Ошибка сервера")
		return
	}
	writeJSON(w, http.StatusOK, map[string]string{"status": "verified"})
}

func (a *API) resendVerification(w http.ResponseWriter, r *http.Request) {
	p := playerFrom(r.Context())
	if p.EmailVerified || !p.HasPassword {
		writeJSON(w, http.StatusOK, map[string]string{"status": "already_verified"})
		return
	}
	if n, _ := a.Store.RecentTokenCount(r.Context(), p.ID, "verify_email", time.Hour); n >= 3 {
		writeError(w, http.StatusTooManyRequests, "Письмо уже отправлено несколько раз. Проверьте папку «Спам» или попробуйте через час.")
		return
	}
	writeJSON(w, http.StatusOK, map[string]any{"status": "sent", "devLink": a.sendVerification(r.Context(), p)})
}

// ---------- Восстановление и смена пароля ----------

func (a *API) forgotPassword(w http.ResponseWriter, r *http.Request) {
	var req struct {
		Email string `json:"email"`
	}
	if !decode(w, r, &req) || a.Store == nil {
		return
	}
	if !a.authLimiter.allow("forgot:" + clientIP(r)) {
		writeError(w, http.StatusTooManyRequests, "Слишком много запросов. Попробуйте через час.")
		return
	}
	// Ответ всегда одинаковый — чтобы нельзя было проверить, зарегистрирована ли почта.
	resp := map[string]any{"status": "sent"}
	email, ok := normEmail(req.Email)
	if ok {
		if id, err := a.Store.PlayerIDByPasswordEmail(r.Context(), email); err == nil {
			if n, _ := a.Store.RecentTokenCount(r.Context(), id, "reset_password", time.Hour); n < 3 {
				if token, err := a.Store.CreateAuthToken(r.Context(), id, "reset_password", resetTTL); err == nil {
					link := a.Cfg.PublicURL + "/reset-password?token=" + token
					body := "Здравствуйте!\n\nКто-то (надеемся, вы) запросил сброс пароля для LRIV BLOT. Новый пароль можно задать по ссылке:\n" +
						link + "\n\nСсылка действует 1 час. Если вы ничего не запрашивали — просто удалите письмо, пароль останется прежним.\n\nКоманда LRIV BLOT"
					if err := a.Cfg.Mail.Send(email, "Сброс пароля — LRIV BLOT", body); err != nil {
						slog.Error("send reset", "err", err)
					}
					if a.Cfg.Dev {
						resp["devLink"] = link
					}
				}
			}
		}
	}
	writeJSON(w, http.StatusOK, resp)
}

func (a *API) resetPassword(w http.ResponseWriter, r *http.Request) {
	var req struct {
		Token    string `json:"token"`
		Password string `json:"password"`
	}
	if !decode(w, r, &req) || a.Store == nil {
		return
	}
	if msg := checkPassword(req.Password, ""); msg != "" {
		writeFieldError(w, "password", msg)
		return
	}
	id, err := a.Store.ConsumeAuthToken(r.Context(), req.Token, "reset_password")
	if err != nil {
		writeError(w, http.StatusBadRequest, "Ссылка устарела или уже использована. Запросите сброс ещё раз.")
		return
	}
	hash, err := password.Hash(req.Password)
	if err == nil {
		err = a.Store.SetPassword(r.Context(), id, hash)
	}
	if err == nil {
		// раз письмо дошло — почта подтверждена
		err = a.Store.MarkEmailVerified(r.Context(), id)
	}
	if err != nil {
		slog.Error("reset password", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось сменить пароль")
		return
	}
	p, err := a.Store.PlayerByID(r.Context(), id)
	if err != nil {
		writeError(w, http.StatusInternalServerError, "Ошибка сервера")
		return
	}
	a.startSession(w, r, p, false, nil)
}

func (a *API) changePassword(w http.ResponseWriter, r *http.Request) {
	var req struct {
		Current string `json:"currentPassword"`
		New     string `json:"newPassword"`
	}
	if !decode(w, r, &req) {
		return
	}
	p := playerFrom(r.Context())
	if p.HasPassword {
		_, hash, err := a.Store.PasswordHashByEmail(r.Context(), p.Email)
		if ok, _ := password.Verify(req.Current, hash); err != nil || !ok {
			writeFieldError(w, "currentPassword", "Текущий пароль неверный")
			return
		}
	} else if p.Email == "" {
		writeError(w, http.StatusBadRequest, "Сначала нужна почта в аккаунте")
		return
	}
	if msg := checkPassword(req.New, p.Email); msg != "" {
		writeFieldError(w, "newPassword", msg)
		return
	}
	hash, err := password.Hash(req.New)
	if err == nil {
		err = a.Store.SetPassword(r.Context(), p.ID, hash)
	}
	if err != nil {
		slog.Error("change password", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось сменить пароль")
		return
	}
	p, _ = a.Store.PlayerByID(r.Context(), p.ID)
	// старые сессии закрыты — открываем новую на этом устройстве
	a.startSession(w, r, p, false, nil)
}

// ---------- Рейтинг и поддержка ----------

func (a *API) leaderboard(w http.ResponseWriter, r *http.Request) {
	if a.Store == nil {
		writeJSON(w, http.StatusOK, map[string]any{"players": []any{}})
		return
	}
	by := r.URL.Query().Get("by")
	rows, err := a.Store.Leaderboard(r.Context(), by, 50, a.Cfg.Dev)
	if err != nil {
		slog.Error("leaderboard", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось загрузить рейтинг")
		return
	}
	writeJSON(w, http.StatusOK, map[string]any{"players": rows})
}

func (a *API) support(w http.ResponseWriter, r *http.Request) {
	if !a.limiter.allow("support:" + clientIP(r)) {
		writeError(w, http.StatusTooManyRequests, "Слишком много обращений. Попробуйте позже.")
		return
	}
	var req struct {
		Name    string `json:"name"`
		Email   string `json:"email"`
		Topic   string `json:"topic"`
		Message string `json:"message"`
	}
	if !decode(w, r, &req) || a.Store == nil {
		return
	}
	name := strings.TrimSpace(req.Name)
	email, ok := normEmail(req.Email)
	msg := strings.TrimSpace(req.Message)
	topics := map[string]bool{"account": true, "payment": true, "game": true, "bug": true, "other": true}
	switch {
	case name == "" || utf8.RuneCountInString(name) > 64:
		writeFieldError(w, "name", "Как к вам обращаться?")
		return
	case !ok:
		writeFieldError(w, "email", "Проверьте адрес почты")
		return
	case !topics[req.Topic]:
		writeFieldError(w, "topic", "Выберите тему")
		return
	case utf8.RuneCountInString(msg) < 10 || utf8.RuneCountInString(msg) > 3000:
		writeFieldError(w, "message", "Опишите вопрос (от 10 до 3000 символов)")
		return
	}
	var pid *int64
	if t := sessionToken(r); t != "" {
		if p, err := a.Store.PlayerBySession(r.Context(), t); err == nil {
			pid = &p.ID
		}
	}
	id, err := a.Store.CreateSupportRequest(r.Context(), pid, name, email, req.Topic, msg)
	if err != nil {
		slog.Error("support", "err", err)
		writeError(w, http.StatusInternalServerError, "Не удалось отправить обращение")
		return
	}
	writeJSON(w, http.StatusCreated, map[string]any{"status": "accepted", "id": id})
}

func writeFieldError(w http.ResponseWriter, field, msg string) {
	writeJSON(w, http.StatusBadRequest, map[string]string{"error": msg, "field": field})
}
