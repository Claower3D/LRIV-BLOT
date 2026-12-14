// Package game — игровой стол поверх движка правил: игрок + 3 бота,
// общение с приложением по WebSocket. Протокол описан в docs/PROTOCOL.md.
package game

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"log/slog"
	"math/rand/v2"
	"time"

	"github.com/lrivblot/server/internal/blot"
)

const HumanSeat = 0 // игрок всегда «внизу»; партнёр-бот — место 2

var botNames = [][3]string{
	{"Арам", "Гаяне", "Давид"},
	{"Нарек", "Ани", "Тигран"},
	{"Гор", "Мариам", "Левон"},
}

// Timing — паузы, чтобы ходы ботов успевали проиграться анимацией.
type Timing struct {
	BotAction  time.Duration
	TrickPause time.Duration
	DealPause  time.Duration
}

var DefaultTiming = Timing{BotAction: 750 * time.Millisecond, TrickPause: 1300 * time.Millisecond, DealPause: 8 * time.Second}

// Conn — то, что столу нужно от соединения (в тестах подменяется).
type Conn interface {
	Read(ctx context.Context) ([]byte, error)
	Write(ctx context.Context, data []byte) error
}

// Stakes — допустимые ставки за стол против ботов (в фишках). 0 — тренировка.
var Stakes = []int64{0, 500, 2_000, 10_000, 50_000}

// WinMultiplier — во сколько раз больше ставки получает пара-победитель.
const WinMultiplier = 2

// Wallet — баланс игрока для ставок. nil — гость, играет только без ставки.
type Wallet interface {
	// Change меняет баланс на delta и возвращает новый; ошибка ErrNoChips — фишек не хватает.
	Change(ctx context.Context, delta int64, reason, ref string) (int64, error)
}

var ErrNoChips = errors.New("недостаточно фишек для этой ставки")

type Table struct {
	Wallet  Wallet
	stake   int64
	paid    bool // ставка списана, выигрыш ещё не выдан
	balance int64
	matchNo int
	id      string
	conn    Conn
	timing  Timing
	names   [4]string
	match   *blot.Match
	rng     *rand.Rand
	event   *Event
	in      chan clientMsg
	readErr chan error
}

type clientMsg struct {
	T      string `json:"t"`
	Target int    `json:"target"`
	Value  int    `json:"value"`
	Trump  string `json:"trump"`
	Kind   string `json:"kind"` // normal | capot | kananch
	Card   string `json:"card"`
	Stake  int64  `json:"stake"`
}

func NewTable(conn Conn, playerName string, timing Timing) *Table {
	rng := rand.New(rand.NewPCG(rand.Uint64(), rand.Uint64()))
	n := botNames[rng.IntN(len(botNames))]
	return &Table{
		conn: conn, timing: timing, rng: rng,
		names: [4]string{playerName, n[0], n[1], n[2]},
		in:    make(chan clientMsg, 8), readErr: make(chan error, 1),
		id:      fmt.Sprintf("%x", rng.Uint64()),
		balance: -1,
	}
}

// Run обслуживает стол, пока соединение живо.
func (t *Table) Run(ctx context.Context) error {
	go t.readLoop(ctx)
	if err := t.send(ctx); err != nil { // приветствие: состояние «нет партии»
		return err
	}
	for {
		// ждём, пока игрок начнёт партию
		if t.match == nil || t.match.Winner >= 0 {
			msg, err := t.wait(ctx, 0)
			if err != nil {
				return err
			}
			if msg != nil && msg.T == "start" {
				if err := t.startMatch(ctx, msg.Target, msg.Stake); err != nil {
					if err := t.sendError(ctx, err.Error()); err != nil {
						return err
					}
					continue
				}
				if err := t.send(ctx); err != nil {
					return err
				}
			}
			continue
		}
		if err := t.step(ctx); err != nil {
			return err
		}
	}
}

func validStake(s int64) bool {
	for _, v := range Stakes {
		if v == s {
			return true
		}
	}
	return false
}

// startMatch начинает партию; ставка списывается сразу.
func (t *Table) startMatch(ctx context.Context, target int, stake int64) error {
	if !validStake(stake) {
		return errors.New("такой ставки нет")
	}
	if stake > 0 && t.Wallet == nil {
		return errors.New("войдите в аккаунт, чтобы играть на фишки")
	}
	t.matchNo++
	if stake > 0 {
		bal, err := t.Wallet.Change(ctx, -stake, "stake", fmt.Sprintf("table:%s:%d:stake", t.id, t.matchNo))
		if err != nil {
			if errors.Is(err, ErrNoChips) {
				return ErrNoChips
			}
			slog.Error("stake debit failed", "err", err)
			return errors.New("не удалось списать ставку, попробуйте ещё раз")
		}
		t.balance = bal
	}
	t.stake, t.paid = stake, stake > 0
	target = blot.DefaultTarget // по правилам партия всегда до 355
	t.match = blot.NewMatch(target, t.rng)
	t.event = &Event{Kind: "deal", Seat: t.match.Deal.Dealer}
	return nil
}

// settle выдаёт выигрыш, когда партия закончилась победой пары игрока.
// Вызывается перед каждой отправкой состояния, поэтому итог партии уже несёт новый баланс.
func (t *Table) settle(ctx context.Context) {
	if !t.paid || t.match == nil || t.match.Winner < 0 {
		return
	}
	t.paid = false
	if t.match.Winner != blot.Team(HumanSeat) {
		return
	}
	bal, err := t.Wallet.Change(ctx, t.stake*WinMultiplier, "win", fmt.Sprintf("table:%s:%d:win", t.id, t.matchNo))
	if err != nil {
		slog.Error("win credit failed", "err", err, "table", t.id)
		return
	}
	t.balance = bal
}

// step — один шаг игры: ход бота или ожидание действия игрока.
func (t *Table) step(ctx context.Context) error {
	m := t.match
	d := m.Deal
	switch d.Phase {
	case blot.PhaseRedeal:
		// показываем, почему пересдача (все пасовали / четыре семёрки), потом раздаём заново
		t.event = &Event{Kind: "redeal", Reason: d.RedealReason}
		if err := t.send(ctx); err != nil {
			return err
		}
		if _, err := t.wait(ctx, t.timing.BotAction); err != nil {
			return err
		}
		m.AfterDeal()
		t.event = &Event{Kind: "deal", Seat: m.Deal.Dealer}
		return t.send(ctx)
	case blot.PhaseDone:
		// показываем итог раздачи, ждём «дальше» или паузу
		if _, err := t.wait(ctx, t.timing.DealPause); err != nil {
			return err
		}
		m.AfterDeal()
		if m.Winner >= 0 {
			t.event = &Event{Kind: "match_end", Team: m.Winner, Reason: m.EndedBy}
		} else {
			t.event = &Event{Kind: "deal", Seat: m.Deal.Dealer}
		}
		return t.send(ctx)
	}

	// Боты вне очереди могут сказать «контра»
	if d.Phase == blot.PhaseBidding {
		for s := 1; s < 4; s++ {
			if s != d.Turn && d.CanContra(s) {
				if a, _, _, _ := d.BotBid(s); a == "contra" {
					if msg, err := t.wait(ctx, t.timing.BotAction); err != nil {
						return err
					} else if msg != nil {
						return t.handle(ctx, *msg) // игрок успел раньше
					}
					_ = d.Contra(s)
					t.event = &Event{Kind: "contra", Seat: s}
					return t.send(ctx)
				}
			}
		}
	}

	// после контры отвечает пара заказчика; если заказал человек — ждём его
	if d.Phase == blot.PhaseBidding && d.AwaitingRecontra() && d.Contract.Seat != HumanSeat {
		msg, err := t.wait(ctx, t.timing.BotAction)
		if err != nil {
			return err
		}
		if msg != nil {
			return t.handle(ctx, *msg) // партнёр-человек успел сказать «реконтра»
		}
		s := d.Contract.Seat
		if a, _, _, _ := d.BotBid(s); a == "recontra" {
			err = d.Recontra(s)
			t.event = &Event{Kind: "recontra", Seat: s}
		} else {
			err = d.Pass(s)
			t.event = &Event{Kind: "pass", Seat: s}
		}
		if err != nil {
			return err
		}
		return t.send(ctx)
	}

	if d.Turn == HumanSeat {
		msg, err := t.wait(ctx, 0)
		if err != nil {
			return err
		}
		if msg != nil {
			return t.handle(ctx, *msg)
		}
		return nil
	}

	// ход бота — с паузой; игрок за это время может сказать «контра»
	msg, err := t.wait(ctx, t.timing.BotAction)
	if err != nil {
		return err
	}
	if msg != nil {
		return t.handle(ctx, *msg)
	}
	s := d.Turn
	switch d.Phase {
	case blot.PhaseBidding:
		a, v, tr, kind := d.BotBid(s)
		switch a {
		case "bid":
			err = d.PlaceBid(s, v, tr, kind)
			t.event = &Event{Kind: "bid", Seat: s, Value: v, Trump: tr.String(), Bid: string(kind)}
		case "recontra":
			err = d.Recontra(s)
			t.event = &Event{Kind: "recontra", Seat: s}
		default:
			err = d.Pass(s)
			t.event = &Event{Kind: "pass", Seat: s}
		}
	case blot.PhasePlay:
		c := d.BotCard(s)
		var done bool
		done, err = d.Play(s, c)
		t.event = &Event{Kind: "play", Seat: s, Card: c.String()}
		if err == nil && done {
			return t.afterTrick(ctx)
		}
	}
	if err != nil {
		slog.Error("bot action failed", "err", err) // не должно случаться: покрыто тестами
		return err
	}
	return t.send(ctx)
}

// afterTrick: сначала показываем полную взятку, потом — кто её взял.
func (t *Table) afterTrick(ctx context.Context) error {
	if err := t.send(ctx); err != nil {
		return err
	}
	time.Sleep(t.timing.TrickPause)
	d := t.match.Deal
	t.event = &Event{Kind: "trick", Seat: d.LastWinner}
	if d.Phase == blot.PhaseDone {
		t.event = &Event{Kind: "deal_end"}
	}
	return t.send(ctx)
}

// handle — действие игрока.
func (t *Table) handle(ctx context.Context, msg clientMsg) error {
	d := t.match.Deal
	var err error
	switch msg.T {
	case "bid":
		var tr blot.Suit
		if tr, err = blot.ParseSuit(msg.Trump); err == nil {
			kind := blot.Kind(msg.Kind)
			if kind == "" {
				kind = blot.KindNormal
			}
			err = d.PlaceBid(HumanSeat, msg.Value, tr, kind)
			t.event = &Event{Kind: "bid", Seat: HumanSeat, Value: msg.Value, Trump: tr.String(), Bid: string(kind)}
		}
	case "pass":
		err = d.Pass(HumanSeat)
		t.event = &Event{Kind: "pass", Seat: HumanSeat}
	case "contra":
		err = d.Contra(HumanSeat)
		t.event = &Event{Kind: "contra", Seat: HumanSeat}
	case "recontra":
		err = d.Recontra(HumanSeat)
		t.event = &Event{Kind: "recontra", Seat: HumanSeat}
	case "play":
		var c blot.Card
		if c, err = blot.ParseCard(msg.Card); err == nil {
			var done bool
			done, err = d.Play(HumanSeat, c)
			t.event = &Event{Kind: "play", Seat: HumanSeat, Card: c.String()}
			if err == nil && done {
				return t.afterTrick(ctx)
			}
		}
	case "start":
		// начать заново: незаконченная партия со ставкой считается проигранной
		t.paid = false
		err = t.startMatch(ctx, msg.Target, msg.Stake)
	case "next", "ping":
		return nil
	default:
		err = errors.New("неизвестное действие")
	}
	if err != nil {
		return t.sendError(ctx, err.Error())
	}
	return t.send(ctx)
}

// wait ждёт сообщение игрока не дольше d (0 — без ограничения).
// Возвращает nil, если время вышло.
func (t *Table) wait(ctx context.Context, d time.Duration) (*clientMsg, error) {
	var timer <-chan time.Time
	if d > 0 {
		tm := time.NewTimer(d)
		defer tm.Stop()
		timer = tm.C
	}
	select {
	case <-ctx.Done():
		return nil, ctx.Err()
	case err := <-t.readErr:
		return nil, err
	case m := <-t.in:
		return &m, nil
	case <-timer:
		return nil, nil
	}
}

func (t *Table) readLoop(ctx context.Context) {
	for {
		b, err := t.conn.Read(ctx)
		if err != nil {
			t.readErr <- err
			return
		}
		var m clientMsg
		if json.Unmarshal(b, &m) != nil || m.T == "" {
			continue
		}
		select {
		case t.in <- m:
		case <-ctx.Done():
			return
		}
	}
}

func (t *Table) send(ctx context.Context) error {
	t.settle(ctx)
	b, err := json.Marshal(t.view())
	if err != nil {
		return err
	}
	t.event = nil
	wctx, cancel := context.WithTimeout(ctx, 10*time.Second)
	defer cancel()
	return t.conn.Write(wctx, b)
}

func (t *Table) sendError(ctx context.Context, msg string) error {
	b, _ := json.Marshal(map[string]string{"t": "error", "message": msg})
	wctx, cancel := context.WithTimeout(ctx, 10*time.Second)
	defer cancel()
	return t.conn.Write(wctx, b)
}
