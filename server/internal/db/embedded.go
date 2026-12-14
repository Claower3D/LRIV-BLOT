package db

import (
	"fmt"
	"io"
	"net"
	"path/filepath"
	"time"

	embeddedpostgres "github.com/fergusstrange/embedded-postgres"
)

// StartEmbedded запускает локальный PostgreSQL прямо из сервера — для разработки
// на компьютере без установленной базы. При первом запуске скачивает PostgreSQL
// (~30 МБ), данные хранит в dir и сохраняет между перезапусками.
// На Railway не используется: там DATABASE_URL указывает на настоящую базу.
func StartEmbedded(dir string, port uint32, logs io.Writer) (url string, stop func() error, err error) {
	abs, err := filepath.Abs(dir)
	if err != nil {
		return "", nil, err
	}
	cfg := embeddedpostgres.DefaultConfig().
		Version(embeddedpostgres.V16).
		Port(port).
		Username("lriv").Password("lriv").Database("lrivblot").
		DataPath(filepath.Join(abs, "data")).
		RuntimePath(filepath.Join(abs, "runtime")).
		BinariesPath(filepath.Join(abs, "bin")).
		CachePath(filepath.Join(abs, "cache")).
		StartTimeout(60 * time.Second).
		Logger(logs)
	url = cfg.GetConnectionURL() + "?sslmode=disable"

	// Если окно сервера закрыли резко, PostgreSQL мог остаться работать в фоне.
	// Тогда просто подключаемся к нему, а не падаем с «порт занят».
	if c, err := net.DialTimeout("tcp", fmt.Sprintf("127.0.0.1:%d", port), time.Second); err == nil {
		c.Close()
		return url, func() error { return nil }, nil
	}

	pg := embeddedpostgres.NewDatabase(cfg)
	if err := pg.Start(); err != nil {
		return "", nil, err
	}
	return url, pg.Stop, nil
}
