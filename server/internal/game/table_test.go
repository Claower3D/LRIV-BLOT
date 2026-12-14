package game

import (
	"context"
	"encoding/json"
	"testing"
	"time"
)

// fakeConn — «телефон», который сам играет: делает первую допустимую заявку/пас и ходит первой допустимой картой.
type fakeConn struct {
	t       *testing.T
	toTable chan []byte
	states  int
	last    View
	done    chan struct{}
	stake   int64
	errs    []string
}

func (f *fakeConn) Read(ctx context.Context) ([]byte, error) {
	select {
	case b := <-f.toTable:
		return b, nil
	case <-ctx.Done():
		return nil, ctx.Err()
	}
}

func (f *fakeConn) Write(ctx context.Context, b []byte) error {
	var v View
	if err := json.Unmarshal(b, &v); err != nil {
		f.t.Fatal(err)
	}
	if v.T == "error" || v.T == "" {
		var e struct{ Message string }
		_ = json.Unmarshal(b, &e)
		f.errs = append(f.errs, e.Message)
		if f.stake > 0 && f.states == 1 {
			close(f.done) // ставку не приняли — партия не начнётся
		}
		return nil
	}
	if v.T != "state" {
		return nil
	}
	f.states++
	f.last = v
	send := func(m map[string]any) { b, _ := json.Marshal(m); f.toTable <- b }
	switch {
	case v.Phase == "lobby":
		send(map[string]any{"t": "start", "stake": f.stake})
	case v.Phase == "match_end":
		close(f.done)
	case v.Phase == "done":
		send(map[string]any{"t": "next"})
	case len(v.Legal.Cards) > 0:
		send(map[string]any{"t": "play", "card": v.Legal.Cards[0].String()})
	case v.Legal.CanRecontra:
		send(map[string]any{"t": "pass"})
	case v.Legal.MinBid == 8 && len(v.Hand) == 8:
		trump := "H"
		if f.states%3 == 0 {
			trump = "AT" // иногда — все козыря
		}
		send(map[string]any{"t": "bid", "value": 8, "trump": trump})
	case v.Legal.CanPass:
		send(map[string]any{"t": "pass"})
	}
	return nil
}

func TestTablePlaysFullMatchOverProtocol(t *testing.T) {
	f := &fakeConn{t: t, toTable: make(chan []byte, 4), done: make(chan struct{})}
	ctx, cancel := context.WithTimeout(context.Background(), 30*time.Second)
	defer cancel()
	tb := NewTable(f, "Тест", Timing{BotAction: time.Millisecond, DealPause: time.Millisecond})
	go tb.Run(ctx)
	select {
	case <-f.done:
	case <-ctx.Done():
		t.Fatalf("match did not finish; last phase %q, states %d", f.last.Phase, f.states)
	}
	if f.last.Winner < 0 || f.last.Target != 355 || (f.last.EndedBy == "" && f.last.Scores[0] < 355 && f.last.Scores[1] < 355) {
		t.Fatalf("bad final state: %+v", f.last.Scores)
	}
	t.Logf("match finished in %d state messages, score %v %s", f.states, f.last.Scores, f.last.EndedBy)
}

type fakeWallet struct {
	bal int64
	log []string
}

func (w *fakeWallet) Change(_ context.Context, delta int64, reason, ref string) (int64, error) {
	if w.bal+delta < 0 {
		return 0, ErrNoChips
	}
	w.bal += delta
	w.log = append(w.log, reason)
	return w.bal, nil
}

func playStake(t *testing.T, w Wallet, stake int64) *fakeConn {
	f := &fakeConn{t: t, toTable: make(chan []byte, 4), done: make(chan struct{}), stake: stake}
	ctx, cancel := context.WithTimeout(context.Background(), 30*time.Second)
	defer cancel()
	tb := NewTable(f, "Тест", Timing{BotAction: time.Millisecond, DealPause: time.Millisecond})
	tb.Wallet = w
	go tb.Run(ctx)
	select {
	case <-f.done:
	case <-ctx.Done():
		t.Fatalf("no finish; phase %q", f.last.Phase)
	}
	return f
}

func TestStakeDebitAndPrize(t *testing.T) {
	for i := 0; i < 6; i++ {
		w := &fakeWallet{bal: 10_000}
		f := playStake(t, w, 2_000)
		won := f.last.Winner == 0
		want := int64(8_000)
		if won {
			want = 12_000
		}
		if w.bal != want || f.last.Balance != want || f.last.Stake != 2_000 || f.last.Prize != 4_000 {
			t.Fatalf("won=%v bal=%d view=%d stake=%d prize=%d log=%v", won, w.bal, f.last.Balance, f.last.Stake, f.last.Prize, w.log)
		}
	}
}

func TestStakeRejected(t *testing.T) {
	f := playStake(t, &fakeWallet{bal: 100}, 500)
	if len(f.errs) == 0 || f.errs[0] != ErrNoChips.Error() {
		t.Fatalf("expected no-chips error, got %v", f.errs)
	}
	g := playStake(t, nil, 500) // гость
	if len(g.errs) == 0 {
		t.Fatal("guest must not play for chips")
	}
	h := playStake(t, nil, 777)
	if len(h.errs) == 0 {
		t.Fatal("unknown stake must be rejected")
	}
}
