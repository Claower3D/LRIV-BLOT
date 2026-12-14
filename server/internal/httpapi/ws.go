package httpapi

import (
	"context"
	"errors"
	"log/slog"
	"net/http"
	"time"

	"github.com/coder/websocket"

	"github.com/lrivblot/server/internal/game"
)

// wsConn адаптирует WebSocket-соединение к интерфейсу стола.
type wsConn struct{ c *websocket.Conn }

func (w wsConn) Read(ctx context.Context) ([]byte, error) {
	_, b, err := w.c.Read(ctx)
	return b, err
}

func (w wsConn) Write(ctx context.Context, b []byte) error {
	return w.c.Write(ctx, websocket.MessageText, b)
}

// gameSocket — GET /ws/game: партия против трёх ботов.
// Авторизация: ?token=… (приложение), заголовок Authorization или cookie сайта.
// Без входа можно играть как гость.
func (a *API) gameSocket(w http.ResponseWriter, r *http.Request) {
	name := "Гость"
	token := r.URL.Query().Get("token")
	if token == "" {
		token = sessionToken(r)
	}
	if token != "" && a.Store != nil {
		if p, err := a.Store.PlayerBySession(r.Context(), token); err == nil {
			name = p.Nickname
		}
	}
	// Партия длится долго: снимаем таймауты чтения/записи HTTP-сервера (30 с),
	// иначе соединение оборвётся посреди игры.
	rc := http.NewResponseController(w)
	_ = rc.SetReadDeadline(time.Time{})
	_ = rc.SetWriteDeadline(time.Time{})

	c, err := websocket.Accept(w, r, &websocket.AcceptOptions{
		// браузерные клиенты — только с нашего сайта; приложения не присылают Origin
		OriginPatterns: []string{"localhost:*", "127.0.0.1:*", r.Host},
	})
	if err != nil {
		return
	}
	defer c.CloseNow()
	c.SetReadLimit(4 << 10)

	ctx := r.Context()
	err = game.NewTable(wsConn{c}, name, game.DefaultTiming).Run(ctx)
	switch {
	case err == nil, errors.Is(err, context.Canceled):
	case websocket.CloseStatus(err) == websocket.StatusNormalClosure, websocket.CloseStatus(err) == websocket.StatusGoingAway:
	default:
		slog.Info("game socket closed", "err", err)
	}
	c.Close(websocket.StatusNormalClosure, "")
}
