package blot

import (
	"errors"
	"math"
	"math/rand/v2"
	"slices"
)

type Phase string

const (
	PhaseBidding Phase = "bidding"
	PhasePlay    Phase = "play"
	PhaseDone    Phase = "done"   // раздача сыграна и посчитана
	PhaseRedeal  Phase = "redeal" // все спасовали или у кого-то четыре семёрки — пересдача
)

const (
	MinBid = 8
	MaxBid = 40
)

// Вид контракта.
type Kind string

const (
	KindNormal  Kind = "normal"  // «X мастей» — набрать не меньше X×10
	KindCapot   Kind = "capot"   // капут — пара берёт все 8 взяток
	KindKananch Kind = "kananch" // кананч — заказавший берёт все 8 взяток один
)

func (k Kind) rank() int {
	switch k {
	case KindCapot:
		return 1
	case KindKananch:
		return 2
	}
	return 0
}

var (
	ErrNotYourTurn = errors.New("сейчас не ваш ход")
	ErrIllegal     = errors.New("так нельзя")
	ErrPhase       = errors.New("сейчас это действие недоступно")
)

// Bid — одна реплика базара.
type Bid struct {
	Seat   int    `json:"seat"`
	Action string `json:"action"` // bid | pass | contra | recontra
	Value  int    `json:"value,omitempty"`
	Kind   Kind   `json:"kind,omitempty"`
	Trump  *Suit  `json:"-"`
	TrumpS string `json:"trump,omitempty"`
}

type Contract struct {
	Seat   int  `json:"seat"`
	Value  int  `json:"value"`
	Trump  Suit `json:"-"`
	Kind   Kind `json:"kind"`
	Double int  `json:"double"` // 0 — нет, 1 — контра, 2 — реконтра
}

// Multiplier — множитель ставки: без контры ×1, контра ×2, реконтра ×4 (для всех контрактов).
func (c Contract) Multiplier() int { return [...]int{1, 2, 4}[c.Double] }

// TotalSai — все очки раздачи в «саях»: 16 (с козырем и бой), 26 (все козыря).
func TotalSai(trump Suit) int {
	if trump == AllTrumps {
		return 26
	}
	return 16
}

// CapotBase / KananchBase — база вместо 16 (26) при капуте и кананче.
func CapotBase(trump Suit) int   { return TotalSai(trump) + 9 }  // 25 или 35
func KananchBase(trump Suit) int { return TotalSai(trump) + 19 } // 35 или 45

type Played struct {
	Seat int  `json:"seat"`
	Card Card `json:"card"`
}

type Result struct {
	Made         bool   `json:"made"`
	Capot        bool   `json:"capot"`        // пара заказчика взяла все 8 взяток
	Kananch      bool   `json:"kananch"`      // заказчик один взял все 8 взяток
	ReverseCapot bool   `json:"reverseCapot"` // «тарс капут»: заказчики не взяли ни одной взятки
	CardPoints   [2]int `json:"cardPoints"`   // очки во взятках, с последней взяткой
	ComboPoints  [2]int `json:"comboPoints"`  // засчитанные комбинации, включая блот-реблот
	Score        [2]int `json:"score"`        // что записывает каждая пара
	BidderTeam   int    `json:"bidderTeam"`
	EndsMatch    bool   `json:"endsMatch"` // капут с контрой выполнен — партия выиграна сразу
}

// Deal — одна раздача.
type Deal struct {
	Dealer       int
	Phase        Phase
	Turn         int
	Hands        [4][]Card
	RedealReason string // "passes" или "sevens"

	// базар
	Bids     []Bid
	Contract *Contract
	passes   int  // пасы подряд
	awaitRe  bool // после контры: пара заказчика решает — реконтра или нет

	// розыгрыш
	Trick      []Played
	LastTrick  []Played
	LastWinner int
	TricksWon  [2]int
	SeatTricks [4]int
	CardPts    [2]int
	Combos     [4][]Combo
	ComboTeam  int
	ComboPts   [2]int
	BelaSeats  []int
	played     int

	Result *Result
}

// NewDeal раздаёт по 8 карт. Первым говорит и ходит игрок слева от сдающего.
// Четыре семёрки на одной руке — сразу пересдача.
func NewDeal(dealer int, rng *rand.Rand) *Deal {
	d := &Deal{Dealer: dealer, Phase: PhaseBidding, Turn: next(dealer), ComboTeam: -1, LastWinner: -1}
	deck := NewDeck(rng)
	for i := 0; i < 4; i++ {
		h := slices.Clone(deck[i*8 : i*8+8])
		sortHand(h)
		d.Hands[(dealer+1+i)%4] = h
	}
	for s := 0; s < 4; s++ {
		if HasFour(d.Hands[s], R7) {
			d.Phase, d.RedealReason = PhaseRedeal, "sevens"
		}
	}
	return d
}

func sortHand(h []Card) {
	slices.SortFunc(h, func(a, b Card) int {
		if a.Suit != b.Suit {
			return int(a.Suit) - int(b.Suit)
		}
		return int(a.Rank) - int(b.Rank)
	})
}

// ---------- Базар ----------

func (d *Deal) biddingOpen() bool {
	return d.Phase == PhaseBidding && !d.awaitRe && (d.Contract == nil || d.Contract.Double == 0)
}

// MinBidFor — наименьшее число, с которым сейчас можно заявить контракт этого вида (0 — нельзя).
// После капута — только капут с большим числом или кананч; после кананча — только кананч с большим числом.
// Очередь не проверяется: кананч можно заявить вне очереди.
func (d *Deal) MinBidFor(kind Kind) int {
	if !d.biddingOpen() {
		return 0
	}
	c := d.Contract
	if c == nil {
		return MinBid
	}
	switch {
	case kind.rank() < c.Kind.rank():
		return 0
	case kind.rank() == c.Kind.rank():
		if c.Value >= MaxBid {
			return 0
		}
		return c.Value + 1
	default:
		return max(c.Value, MinBid)
	}
}

// MinNextBid — обычная заявка (для совместимости).
func (d *Deal) MinNextBid() int { return d.MinBidFor(KindNormal) }

// CanBid — может ли игрок сейчас заявить контракт такого вида.
func (d *Deal) CanBid(seat int, kind Kind) bool {
	if d.MinBidFor(kind) == 0 {
		return false
	}
	return kind == KindKananch || seat == d.Turn
}

// CanContra — может ли игрок сказать «контра» (вне очереди, пока базар идёт).
func (d *Deal) CanContra(seat int) bool {
	return d.biddingOpen() && d.Contract != nil && Team(seat) != Team(d.Contract.Seat)
}

// CanRecontra — после контры ответить может пара, взявшая базар.
func (d *Deal) CanRecontra(seat int) bool {
	return d.Phase == PhaseBidding && d.awaitRe && Team(seat) == Team(d.Contract.Seat)
}

func (d *Deal) AwaitingRecontra() bool { return d.awaitRe }

// PlaceBid — заявка: число, масть (S H D C), бой (NoTrump) или все козыря (AllTrumps), вид контракта.
func (d *Deal) PlaceBid(seat, value int, trump Suit, kind Kind) error {
	if kind == "" {
		kind = KindNormal
	}
	if !d.biddingOpen() {
		return ErrPhase
	}
	if kind != KindKananch && seat != d.Turn {
		return ErrNotYourTurn
	}
	min := d.MinBidFor(kind)
	if min == 0 || value < min || value > MaxBid || trump < AllTrumps || trump > Clubs {
		return ErrIllegal
	}
	t := trump
	d.Bids = append(d.Bids, Bid{Seat: seat, Action: "bid", Value: value, Kind: kind, Trump: &t, TrumpS: t.String()})
	d.Contract = &Contract{Seat: seat, Value: value, Trump: trump, Kind: kind}
	d.passes = 0
	d.Turn = next(seat)
	return nil
}

// Pass — пас. Базар заканчивается после 4 пасов подряд: без заявок — пересдача,
// иначе старшая заявка становится контрактом.
func (d *Deal) Pass(seat int) error {
	if d.Phase != PhaseBidding {
		return ErrPhase
	}
	if d.awaitRe { // пара заказчика отказалась от реконтры — играем с контрой
		if !d.CanRecontra(seat) {
			return ErrNotYourTurn
		}
		d.Bids = append(d.Bids, Bid{Seat: seat, Action: "pass"})
		d.awaitRe = false
		d.startPlay()
		return nil
	}
	if seat != d.Turn {
		return ErrNotYourTurn
	}
	d.Bids = append(d.Bids, Bid{Seat: seat, Action: "pass"})
	d.Turn = next(seat)
	d.passes++
	if d.passes == 4 {
		if d.Contract == nil {
			d.Phase, d.RedealReason = PhaseRedeal, "passes"
		} else {
			d.startPlay()
		}
	}
	return nil
}

// Contra — соперники оспаривают контракт: ставка ×2, базар останавливается,
// пара заказчика может ответить реконтрой.
func (d *Deal) Contra(seat int) error {
	if !d.CanContra(seat) {
		return ErrIllegal
	}
	d.Bids = append(d.Bids, Bid{Seat: seat, Action: "contra"})
	d.Contract.Double = 1
	d.awaitRe = true
	d.Turn = d.Contract.Seat
	return nil
}

func (d *Deal) Recontra(seat int) error {
	if !d.CanRecontra(seat) {
		return ErrIllegal
	}
	d.Bids = append(d.Bids, Bid{Seat: seat, Action: "recontra"})
	d.Contract.Double = 2
	d.awaitRe = false
	d.startPlay()
	return nil
}

func (d *Deal) startPlay() {
	d.Phase = PhasePlay
	d.Turn = next(d.Dealer)
	tr := d.Contract.Trump
	for s := 0; s < 4; s++ {
		d.Combos[s] = FindCombos(s, d.Hands[s], tr)
	}
	ApplyEights(d.Combos[:], d.Hands)
	d.ComboTeam, d.ComboPts = ResolveCombos(d.Combos[:], next(d.Dealer), tr)
	// блот-реблот (К + Д козыря на одной руке) засчитывается всегда;
	// во «всех козырях» — за каждую такую пару
	for s := 0; s < 4; s++ {
		for su := Spades; su <= Clubs; su++ {
			if (tr == AllTrumps || su == tr) &&
				slices.Contains(d.Hands[s], Card{su, RK}) && slices.Contains(d.Hands[s], Card{su, RQ}) {
				d.BelaSeats = append(d.BelaSeats, s)
				d.ComboPts[Team(s)] += 20
			}
		}
	}
}

// ---------- Розыгрыш ----------

// winning — кто сейчас берёт взятку.
func (d *Deal) winning() (Played, bool) {
	if len(d.Trick) == 0 {
		return Played{}, false
	}
	lead := d.Trick[0].Card.Suit
	w := d.Trick[0]
	for _, p := range d.Trick[1:] {
		if Beats(p.Card, w.Card, lead, d.Contract.Trump) {
			w = p
		}
	}
	return w, true
}

// LegalCards — какими картами игрок может сходить сейчас.
//   - Есть масть хода — кладёт её (не обязательно старшую).
//   - Нет масти — обязан бросить козырь, по возможности старше уже лежащих.
//     Исключение: взятку держит партнёр — тогда любая карта.
//   - Нет ни масти, ни козыря — любая карта. В бое и «всех козырях» без масти — любая карта.
func (d *Deal) LegalCards(seat int) []Card {
	if d.Phase != PhasePlay || seat != d.Turn {
		return nil
	}
	hand := d.Hands[seat]
	if len(d.Trick) == 0 {
		return slices.Clone(hand)
	}
	trump := d.Contract.Trump
	lead := d.Trick[0].Card.Suit
	of := func(s Suit) []Card {
		var r []Card
		for _, c := range hand {
			if c.Suit == s {
				r = append(r, c)
			}
		}
		return r
	}
	if follow := of(lead); len(follow) > 0 {
		return follow
	}
	if trump < 0 {
		return slices.Clone(hand)
	}
	w, _ := d.winning()
	trumps := of(trump)
	if len(trumps) == 0 || Team(w.Seat) == Team(seat) {
		return slices.Clone(hand)
	}
	if w.Card.Suit == trump {
		var higher []Card
		for _, c := range trumps {
			if Power(c, trump) > Power(w.Card, trump) {
				higher = append(higher, c)
			}
		}
		if len(higher) > 0 {
			return higher
		}
	}
	return trumps
}

// Play — ход картой. Возвращает true, если этим ходом закрылась взятка.
func (d *Deal) Play(seat int, c Card) (trickDone bool, err error) {
	if d.Phase != PhasePlay {
		return false, ErrPhase
	}
	if seat != d.Turn {
		return false, ErrNotYourTurn
	}
	if !slices.Contains(d.LegalCards(seat), c) {
		return false, ErrIllegal
	}
	i := slices.Index(d.Hands[seat], c)
	d.Hands[seat] = slices.Delete(d.Hands[seat], i, i+1)
	d.Trick = append(d.Trick, Played{seat, c})
	d.played++
	if len(d.Trick) < 4 {
		d.Turn = next(seat)
		return false, nil
	}
	w, _ := d.winning()
	pts := 0
	for _, p := range d.Trick {
		pts += Points(p.Card, d.Contract.Trump)
	}
	team := Team(w.Seat)
	d.TricksWon[team]++
	d.SeatTricks[w.Seat]++
	d.CardPts[team] += pts
	d.LastTrick, d.LastWinner = d.Trick, w.Seat
	d.Trick = nil
	d.Turn = w.Seat
	if d.played == 32 {
		d.CardPts[team] += 10 // последняя взятка
		d.finish()
	}
	return true, nil
}

// ---------- Подсчёт ----------
//
// Очки взяток делятся на 10 («саи»), к ним прибавляются бонусы.
//   Выполнен без контры: заказчики — заявка×множитель + база − саи соперников + свои бонусы;
//                         соперники — свои саи + свои бонусы.
//   Выполнен с контрой/реконтрой: заказчики — заявка×множитель + база + все бонусы; соперники — 0.
//   Провален: заказчики — 0; соперники — заявка×множитель + база + все бонусы.
// База: 16 (все козыря — 26); капут 25 (35); кананч 35 (45).

func (d *Deal) finish() {
	c := d.Contract
	bt := Team(c.Seat)
	dt := 1 - bt
	tr := c.Trump

	r := &Result{BidderTeam: bt, CardPoints: d.CardPts, ComboPoints: d.ComboPts}
	r.Capot = d.TricksWon[bt] == 8
	r.Kananch = d.SeatTricks[c.Seat] == 8
	r.ReverseCapot = d.TricksWon[bt] == 0

	base := TotalSai(tr)
	switch c.Kind {
	case KindCapot:
		r.Made, base = r.Capot, CapotBase(tr)
	case KindKananch:
		r.Made, base = r.Kananch, KananchBase(tr)
	default:
		r.Made = r.Capot || d.CardPts[bt]+d.ComboPts[bt] >= c.Value*10
		if r.Capot {
			base = CapotBase(tr) // капут без заявки — тоже бонус
		}
	}

	bc, dc := roundSai(d.ComboPts[bt]), roundSai(d.ComboPts[dt])
	oppSai := roundSai(d.CardPts[dt])
	stake := c.Value * c.Multiplier()
	switch {
	case !r.Made:
		r.Score[dt] = stake + base + bc + dc
	case c.Double > 0:
		r.Score[bt] = stake + base + bc + dc
	default:
		r.Score[bt] = max(stake+base-oppSai+bc, 0)
		r.Score[dt] = oppSai + dc
	}
	r.EndsMatch = r.Made && c.Kind == KindCapot && c.Double > 0
	d.Result = r
	d.Phase = PhaseDone
}

func roundSai(p int) int { return int(math.Round(float64(p) / 10)) }
