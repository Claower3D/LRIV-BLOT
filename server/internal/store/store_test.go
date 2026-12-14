package store

import (
	"context"
	"errors"
	"os"
	"testing"

	"github.com/jackc/pgx/v5/pgxpool"
)

// Запуск: TEST_DATABASE_URL=postgres://... go test ./internal/store
// (таблицы должны быть созданы миграциями — достаточно один раз запустить сервер)
func TestOrderPaidOnlyOnce(t *testing.T) {
	url := os.Getenv("TEST_DATABASE_URL")
	if url == "" {
		t.Skip("TEST_DATABASE_URL not set")
	}
	ctx := context.Background()
	pool, err := pgxpool.New(ctx, url)
	if err != nil {
		t.Fatal(err)
	}
	defer pool.Close()
	s := &Store{DB: pool}

	p, _, err := s.LoginOrRegister(ctx, Identity{Provider: "dev", Subject: "test-once", Name: "Test"}, 100)
	if err != nil {
		t.Fatal(err)
	}
	o, err := s.CreateOrder(ctx, p.ID, "chips_10k", 10_000, 99, "USD", "test")
	if err != nil {
		t.Fatal(err)
	}
	b1, err := s.MarkOrderPaid(ctx, o.ID, "x")
	if err != nil {
		t.Fatal(err)
	}
	if _, err := s.MarkOrderPaid(ctx, o.ID, "x"); !errors.Is(err, ErrAlreadyApplied) {
		t.Fatalf("second payment: want ErrAlreadyApplied, got %v", err)
	}
	after, _ := s.PlayerByID(ctx, p.ID)
	if after.Chips != b1 {
		t.Fatalf("balance changed on duplicate payment: %d -> %d", b1, after.Chips)
	}
}
