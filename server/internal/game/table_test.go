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
	if v.T != "state" {
		return nil
	}
	f.states++
	f.last = v
	send := func(m map[string]any) { b, _ := json.Marshal(m); f.toTable <- b }
	switch {
	case v.Phase == "lobby":
		send(map[string]any{"t": "start"})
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
