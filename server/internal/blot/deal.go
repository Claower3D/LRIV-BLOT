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
	PhaseRedeal  Phase = "redeal" // все спасовали — пересдача
)

const (
	MinBid   = 8
	MaxBid   = 24
	CapotBid = 25 // заявка на капот (все 8 взяток)
)

var (
	ErrNotYourTurn = errors.New("сейчас не ваш ход")
	ErrIllegal     = errors.New("так ходить нельзя")
	ErrPhase       = errors.New("сейчас это действие недоступно")
)

// Bid — одна реплика базара.
type Bid struct {
	Seat   int    `json:"seat"`
	Action string `json:"action"` // bid | pass | contra | recontra
	Value  int    `json:"value,omitempty"`
	Trump  *Suit  `json:"-"`
	TrumpS string `json:"trump,omitempty"`
}

type Contract struct {
	Seat   int  `json:"seat"`
	Value  int  `json:"value"` // 8…24 или 25 — капот
	Trump  Suit `json:"-"`
	Double int  `json:"double"` // 0 — нет, 1 — контра, 2 — реконтра
}

func (c Contract) Capot() bool { return c.Value == CapotBid }

// Multiplier — множитель ставки (как в правилах на сайте).
func (c Contract) Multiplier() int {
	if c.Trump == NoTrump {
		return [...]int{2, 3, 5}[c.Double]
	}
	return [...]int{1, 2, 4}[c.Double]
}

type Played struct {
	Seat int  `json:"seat"`
	Card Card `json:"card"`
}

type Result struct {
	Made        bool   `json:"made"`
	Capot       bool   `json:"capot"`
	CardPoints  [2]int `json:"cardPoints"`  // малые очки во взятках, с последней взяткой
	ComboPoints [2]int `json:"comboPoints"` // засчитанные комбинации, включая белу
	Score       [2]int `json:"score"`       // что записывает каждая пара (сай)
	BidderTeam  int    `json:"bidderTeam"`
}

// Deal — одна раздача.
type Deal struct {
	Dealer int
	Phase  Phase
	Turn   int
	Hands  [4][]Card

	// базар
	Bids     []Bid
	Contract *Contract
	passes   int  // пасы подряд после последней заявки
	opening  int  // пасы до первой заявки
	awaitRe  bool // после контры: заказчик решает — реконтра или нет

	// розыгрыш
	Trick      []Played
	LastTrick  []Played
	LastWinner int
	TricksWon  [2]int
	CardPts    [2]int
	Combos     [4][]Combo
	ComboTeam  int
	ComboPts   [2]int
	BelaSeat   int
	played     int

	Result *Result
}

// NewDeal раздаёт по 8 карт. Первым говорит и ходит игрок слева от сдающего.
func NewDeal(dealer int, rng *rand.Rand) *Deal {
	d := &Deal{Dealer: dealer, Phase: PhaseBidding, Turn: next(dealer), BelaSeat: -1, ComboTeam: -1, LastWinner: -1}
	deck := NewDeck(rng)
	for i := 0; i < 4; i++ {
		h := slices.Clone(deck[i*8 : i*8+8])
		sortHand(h)
		d.Hands[(dealer+1+i)%4] = h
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

// MinNextBid — минимальная заявка, которую можно сделать сейчас (0 — нельзя).
func (d *Deal) MinNextBid() int {
	if d.Phase != PhaseBidding || d.awaitRe || (d.Contract != nil && d.Contract.Double > 0) {
		return 0
	}
	if d.Contract == nil {
		return MinBid
	}
	if d.Contract.Value >= CapotBid {
		return 0
	}
	return d.Contract.Value + 1
}

// CanContra — может ли игрок сказать «контра» (вне очереди, пока базар идёт).
func (d *Deal) CanContra(seat int) bool {
	return d.Phase == PhaseBidding && d.Contract != nil && d.Contract.Double == 0 && !d.awaitRe &&
		Team(seat) != Team(d.Contract.Seat)
}

func (d *Deal) AwaitingRecontra() bool { return d.awaitRe }

// PlaceBid — заявка: value 8…24 или 25 (капот), trump — масть или NoTrump (бой).
func (d *Deal) PlaceBid(seat, value int, trump Suit) error {
	if d.Phase != PhaseBidding || d.awaitRe {
		return ErrPhase
	}
	if seat != d.Turn {
		return ErrNotYourTurn
	}
	min := d.MinNextBid()
	if min == 0 || value < min || value > CapotBid || (value > MaxBid && value != CapotBid) {
		return ErrIllegal
	}
	t := trump
	d.Bids = append(d.Bids, Bid{Seat: seat, Action: "bid", Value: value, Trump: &t, TrumpS: t.String()})
	d.Contract = &Contract{Seat: seat, Value: value, Trump: trump}
	d.passes = 0
	d.Turn = next(seat)
	return nil
}

func (d *Deal) Pass(seat int) error {
	if d.Phase != PhaseBidding {
		return ErrPhase
	}
	if d.awaitRe { // заказчик отказался от реконтры — играем с контрой
		if seat != d.Contract.Seat {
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
	if d.Contract == nil {
		d.opening++
		if d.opening == 4 {
			d.Phase = PhaseRedeal
		}
		return nil
	}
	d.passes++
	if d.passes == 3 {
		d.startPlay()
	}
	return nil
}

// Contra — вызов: ставка ×2, базар заканчивается, заказчик может ответить реконтрой.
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
	if d.Phase != PhaseBidding || !d.awaitRe || seat != d.Contract.Seat {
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
		if tr != NoTrump && slices.Contains(d.Hands[s], Card{tr, RK}) && slices.Contains(d.Hands[s], Card{tr, RQ}) {
			d.BelaSeat = s
		}
	}
	d.ComboTeam, d.ComboPts = ResolveCombos(d.Combos[:], next(d.Dealer))
	if d.BelaSeat >= 0 {
		d.ComboPts[Team(d.BelaSeat)] += 20 // бела засчитывается всегда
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
	w, _ := d.winning()
	of := func(s Suit) []Card {
		var r []Card
		for _, c := range hand {
			if c.Suit == s {
				r = append(r, c)
			}
		}
		return r
	}
	higherTrumps := func(cs []Card) []Card {
		var r []Card
		for _, c := range cs {
			if w.Card.Suit != trump || Power(c, trump) > Power(w.Card, trump) {
				r = append(r, c)
			}
		}
		return r
	}

	follow := of(lead)
	if len(follow) > 0 {
		// ход в козырь — обязательно перебить старший козырь на столе, если можешь
		if trump != NoTrump && lead == trump {
			if h := higherTrumps(follow); len(h) > 0 {
				return h
			}
		}
		return follow
	}
	if trump == NoTrump {
		return slices.Clone(hand)
	}
	trumps := of(trump)
	if len(trumps) == 0 || Team(w.Seat) == Team(seat) {
		return slices.Clone(hand) // нечем бить или взятку держит партнёр — любая карта
	}
	if w.Card.Suit == trump {
		if h := higherTrumps(trumps); len(h) > 0 {
			return h
		}
		return slices.Clone(hand) // перебить нечем — не обязан подкозыривать
	}
	return trumps // масти нет, взятку держит соперник — бить козырем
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

func (d *Deal) finish() {
	c := d.Contract
	bt := Team(c.Seat)
	dt := 1 - bt
	m := c.Multiplier()
	capot := d.TricksWon[dt] == 0

	r := &Result{BidderTeam: bt, Capot: capot, CardPoints: d.CardPts, ComboPoints: d.ComboPts}
	bc := roundSai(d.ComboPts[bt])
	dc := roundSai(d.ComboPts[dt])
	bidderSai := roundSai(d.CardPts[bt])
	if capot {
		bidderSai = 16
	}
	defenderSai := 16 - bidderSai

	if c.Capot() {
		r.Made = capot
	} else {
		r.Made = capot || d.CardPts[bt]+d.ComboPts[bt] >= c.Value*10
	}
	base := 16
	if capot {
		base = 25
	}
	stake := c.Value * m
	switch {
	case !r.Made: // «внутри»
		r.Score[dt] = stake + 16 + bc + dc
	case c.Double > 0:
		r.Score[bt] = stake + base + bc + dc
	case capot:
		r.Score[bt] = stake + base + bc
	default:
		r.Score[bt] = stake + bidderSai + bc
		r.Score[dt] = defenderSai + dc
	}
	d.Result = r
	d.Phase = PhaseDone
}

func roundSai(p int) int { return int(math.Round(float64(p) / 10)) }
