// Package auth проверяет ID-токены «Войти через Google» и «Войти через Apple».
//
// Сайт и мобильное приложение получают у Google/Apple подписанный ID-токен (JWT)
// и присылают его на сервер. Сервер проверяет подпись по открытым ключам
// провайдера, срок действия, издателя и то, что токен выдан именно нашему
// приложению (audience). Пароли мы не храним вообще.
package auth

import (
	"context"
	"errors"
	"fmt"
	"slices"
	"sync"

	"github.com/coreos/go-oidc/v3/oidc"

	"github.com/lrivblot/server/internal/store"
)

var ErrNotConfigured = errors.New("provider not configured")

type Verifier struct {
	issuer    string
	provider  string
	audiences []string // web client id, Android, iOS — все наши приложения

	mu       sync.Mutex
	verifier *oidc.IDTokenVerifier
}

func NewGoogle(clientIDs []string) *Verifier {
	return &Verifier{issuer: "https://accounts.google.com", provider: "google", audiences: clientIDs}
}

func NewApple(clientIDs []string) *Verifier {
	return &Verifier{issuer: "https://appleid.apple.com", provider: "apple", audiences: clientIDs}
}

func (v *Verifier) Enabled() bool { return v != nil && len(v.audiences) > 0 }

// init лениво загружает ключи провайдера (сервер стартует даже без интернета);
// при ошибке попробует снова на следующем запросе.
func (v *Verifier) init(ctx context.Context) (*oidc.IDTokenVerifier, error) {
	v.mu.Lock()
	defer v.mu.Unlock()
	if v.verifier != nil {
		return v.verifier, nil
	}
	p, err := oidc.NewProvider(context.WithoutCancel(ctx), v.issuer)
	if err != nil {
		return nil, err
	}
	// audience проверяем сами — их может быть несколько
	v.verifier = p.Verifier(&oidc.Config{SkipClientIDCheck: true})
	return v.verifier, nil
}

type claims struct {
	Email         string `json:"email"`
	EmailVerified any    `json:"email_verified"` // Apple присылает строку "true"
	Name          string `json:"name"`
	Picture       string `json:"picture"`
}

// Verify проверяет токен и возвращает, кто вошёл.
func (v *Verifier) Verify(ctx context.Context, rawIDToken string) (store.Identity, error) {
	if !v.Enabled() {
		return store.Identity{}, ErrNotConfigured
	}
	verifier, err := v.init(ctx)
	if err != nil {
		return store.Identity{}, fmt.Errorf("load %s keys: %w", v.provider, err)
	}
	tok, err := verifier.Verify(ctx, rawIDToken)
	if err != nil {
		return store.Identity{}, err
	}
	if !slices.ContainsFunc(tok.Audience, func(a string) bool { return slices.Contains(v.audiences, a) }) {
		return store.Identity{}, errors.New("token issued for another app")
	}
	var c claims
	if err := tok.Claims(&c); err != nil {
		return store.Identity{}, err
	}
	verified := c.EmailVerified == true || c.EmailVerified == "true"
	id := store.Identity{Provider: v.provider, Subject: tok.Subject, Name: c.Name, AvatarURL: c.Picture}
	if verified {
		id.Email = c.Email
	}
	return id, nil
}
