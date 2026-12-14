// Package blot — правила армянского Базар Блота: карты, раздача, базар,
// розыгрыш, комбинации и подсчёт очков. Сервер — единственный судья:
// клиент только показывает стол и присылает выбранные действия.
//
// Формулы подсчёта совпадают с web/src/lib/blot.ts (калькулятор на сайте).
package blot

import (
	"encoding/json"
	"fmt"
	"math/rand/v2"
)

type Suit int8

const (
	Spades Suit = iota
	Hearts
	Diamonds
	Clubs
	NoTrump   Suit = -1 // «бой» — игра без козыря
	AllTrumps Suit = -2 // «все козыря» — каждая масть играет как козырная
)

var suitCodes = [...]byte{'S', 'H', 'D', 'C'}

func (s Suit) String() string {
	switch s {
	case NoTrump:
		return "NT"
	case AllTrumps:
		return "AT"
	}
	return string(suitCodes[s])
}

func ParseSuit(v string) (Suit, error) {
	switch v {
	case "S":
		return Spades, nil
	case "H":
		return Hearts, nil
	case "D":
		return Diamonds, nil
	case "C":
		return Clubs, nil
	case "NT":
		return NoTrump, nil
	case "AT":
		return AllTrumps, nil
	}
	return 0, fmt.Errorf("unknown suit %q", v)
}

// Rank — в естественном порядке последовательностей: 7 8 9 10 В Д К Т.
type Rank int8

const (
	R7 Rank = iota
	R8
	R9
	R10
	RJ
	RQ
	RK
	RA
)

var rankCodes = [...]byte{'7', '8', '9', 'T', 'J', 'Q', 'K', 'A'}

type Card struct {
	Suit Suit
	Rank Rank
}

// Код карты для клиента: достоинство + масть, например "JC" (валет треф), "TH" (десятка червей).
func (c Card) String() string { return string([]byte{rankCodes[c.Rank], suitCodes[c.Suit]}) }

func ParseCard(v string) (Card, error) {
	if len(v) != 2 {
		return Card{}, fmt.Errorf("bad card %q", v)
	}
	var c Card
	r := -1
	for i, b := range rankCodes {
		if b == v[0] {
			r = i
		}
	}
	s, err := ParseSuit(v[1:])
	if r < 0 || err != nil || s < 0 {
		return Card{}, fmt.Errorf("bad card %q", v)
	}
	c.Rank, c.Suit = Rank(r), s
	return c, nil
}

func (c Card) MarshalJSON() ([]byte, error) { return json.Marshal(c.String()) }
func (c *Card) UnmarshalJSON(b []byte) error {
	var s string
	if err := json.Unmarshal(b, &s); err != nil {
		return err
	}
	p, err := ParseCard(s)
	*c = p
	return err
}

// ---------- Сила и стоимость ----------

// сила в козыре: В 9 Т 10 К Д 8 7
var trumpPower = [...]int{R7: 0, R8: 1, R9: 6, R10: 4, RJ: 7, RQ: 2, RK: 3, RA: 5}

// сила в простой масти и в бое: Т 10 К Д В 9 8 7
var plainPower = [...]int{R7: 0, R8: 1, R9: 2, R10: 6, RJ: 3, RQ: 4, RK: 5, RA: 7}

// Стоимость карт (правила LRIV BLOT):
//
//	с козырем: козырь В20 9·14 Т11 10·10 К4 Д3, простые Т11 10·10 К4 Д3 В2 — всего 152 (+10 за последнюю);
//	бой:       Т19 10·10 К4 Д3 В2 — всего 152 (+10);
//	все козыря: В20 9·15 Т11 10·10 К4 Д3 в каждой масти — всего 252 (+10).
var trumpPoints = [...]int{R7: 0, R8: 0, R9: 14, R10: 10, RJ: 20, RQ: 3, RK: 4, RA: 11}
var plainPoints = [...]int{R7: 0, R8: 0, R9: 0, R10: 10, RJ: 2, RQ: 3, RK: 4, RA: 11}
var boyPoints = [...]int{R7: 0, R8: 0, R9: 0, R10: 10, RJ: 2, RQ: 3, RK: 4, RA: 19}
var allTrumpPoints = [...]int{R7: 0, R8: 0, R9: 15, R10: 10, RJ: 20, RQ: 3, RK: 4, RA: 11}

// IsTrump — козырная ли карта в этом контракте (во «всех козырях» — любая).
func IsTrump(c Card, trump Suit) bool {
	return trump == AllTrumps || (trump >= 0 && c.Suit == trump)
}

// Points — стоимость карты при данном контракте.
func Points(c Card, trump Suit) int {
	switch {
	case trump == NoTrump:
		return boyPoints[c.Rank]
	case trump == AllTrumps:
		return allTrumpPoints[c.Rank]
	case c.Suit == trump:
		return trumpPoints[c.Rank]
	default:
		return plainPoints[c.Rank]
	}
}

// Power — сила карты внутри её масти.
func Power(c Card, trump Suit) int {
	if IsTrump(c, trump) {
		return trumpPower[c.Rank]
	}
	return plainPower[c.Rank]
}

// Beats — побьёт ли карта a карту b во взятке с мастью хода lead.
// Козырь бьёт любую некозырную; в одной масти решает сила; чужая масть (не козырь) не бьёт.
// Во «всех козырях» масти между собой не бьются — берёт старшая карта масти хода.
func Beats(a, b Card, lead, trump Suit) bool {
	if a.Suit == b.Suit {
		return Power(a, trump) > Power(b, trump)
	}
	if trump >= 0 {
		aT, bT := a.Suit == trump, b.Suit == trump
		if aT != bT {
			return aT
		}
	}
	return a.Suit == lead
}

// NewDeck — 32 карты. Перемешивается переданным генератором.
func NewDeck(rng *rand.Rand) []Card {
	d := make([]Card, 0, 32)
	for s := Spades; s <= Clubs; s++ {
		for r := R7; r <= RA; r++ {
			d = append(d, Card{s, r})
		}
	}
	rng.Shuffle(len(d), func(i, j int) { d[i], d[j] = d[j], d[i] })
	return d
}

// Team — пары: места 0 и 2 против 1 и 3.
func Team(seat int) int { return seat % 2 }

func next(seat int) int { return (seat + 1) % 4 }
