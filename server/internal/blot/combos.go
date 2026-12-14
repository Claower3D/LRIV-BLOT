package blot

import "sort"

type ComboKind string

const (
	Terz    ComboKind = "terz"    // 3 подряд одной масти — 20
	Fifty   ComboKind = "fifty"   // 4 подряд — 50
	Hundred ComboKind = "hundred" // 5+ подряд — 100
	Four    ComboKind = "four"    // четыре одинаковых
)

type Combo struct {
	Seat   int       `json:"seat"`
	Kind   ComboKind `json:"kind"`
	Points int       `json:"points"`
	Cards  []Card    `json:"cards"`
	length int
	top    Rank
	trump  bool
}

// FourValue — стоимость четырёх одинаковых карт.
//
//	          с козырем   бой   все козыря
//	В            200      100      200
//	9            140        0      150
//	Т            110      190      110
//	10, К, Д     100      100      100
//	8, 7           0        0        0   (у них особое действие, см. ниже)
func FourValue(r Rank, trump Suit) int {
	switch r {
	case RJ:
		if trump == NoTrump {
			return 100
		}
		return 200
	case R9:
		switch trump {
		case NoTrump:
			return 0
		case AllTrumps:
			return 150
		}
		return 140
	case RA:
		if trump == NoTrump {
			return 190
		}
		return 110
	case R10, RK, RQ:
		return 100
	}
	return 0
}

// fourOrder — старшинство четвёрок при равной стоимости:
// с козырем и все козыря В > 9 > Т > 10 > К > Д; в бое Т > 10 > К > Д > В.
func fourOrder(r Rank, trump Suit) int {
	if trump == NoTrump {
		return [...]int{R7: 0, R8: 0, R9: 0, R10: 4, RJ: 1, RQ: 2, RK: 3, RA: 5}[r]
	}
	return [...]int{R7: 0, R8: 0, R9: 5, R10: 3, RJ: 6, RQ: 1, RK: 2, RA: 4}[r]
}

// HasFour — есть ли на руке все четыре карты достоинства r.
func HasFour(hand []Card, r Rank) bool {
	n := 0
	for _, c := range hand {
		if c.Rank == r {
			n++
		}
	}
	return n == 4
}

// FindCombos — все комбинации на руке игрока (четвёрки и последовательности).
func FindCombos(seat int, hand []Card, trump Suit) []Combo {
	var out []Combo
	byRank := map[Rank][]Card{}
	bySuit := map[Suit][]Rank{}
	for _, c := range hand {
		byRank[c.Rank] = append(byRank[c.Rank], c)
		bySuit[c.Suit] = append(bySuit[c.Suit], c.Rank)
	}
	for r, cs := range byRank {
		if len(cs) == 4 {
			if v := FourValue(r, trump); v > 0 {
				out = append(out, Combo{Seat: seat, Kind: Four, Points: v, Cards: cs, length: 4, top: r})
			}
		}
	}
	for s, ranks := range bySuit {
		sort.Slice(ranks, func(i, j int) bool { return ranks[i] < ranks[j] })
		start := 0
		for i := 1; i <= len(ranks); i++ {
			if i < len(ranks) && ranks[i] == ranks[i-1]+1 {
				continue
			}
			if n := i - start; n >= 3 {
				c := Combo{Seat: seat, length: n, top: ranks[i-1], trump: IsTrump(Card{s, R7}, trump) && trump != AllTrumps}
				for k := start; k < i; k++ {
					c.Cards = append(c.Cards, Card{s, ranks[k]})
				}
				switch {
				case n == 3:
					c.Kind, c.Points = Terz, 20
				case n == 4:
					c.Kind, c.Points = Fifty, 50
				default:
					c.Kind, c.Points = Hundred, 100
				}
				out = append(out, c)
			}
			start = i
		}
	}
	sort.Slice(out, func(i, j int) bool { return stronger(out[i], out[j], trump) })
	return out
}

// stronger — какая комбинация сильнее (без учёта места игрока):
//  1. больше очков;
//  2. при равных очках четвёрка сильнее последовательности;
//  3. две четвёрки — по старшинству достоинства;
//  4. две последовательности — у кого старше верхняя карта;
//  5. затем козырная масть.
func stronger(a, b Combo, trump Suit) bool {
	if a.Points != b.Points {
		return a.Points > b.Points
	}
	aF, bF := a.Kind == Four, b.Kind == Four
	if aF != bF {
		return aF
	}
	if aF {
		return fourOrder(a.top, trump) > fourOrder(b.top, trump)
	}
	if a.top != b.top {
		return a.top > b.top
	}
	return a.trump && !b.trump
}

func equalCombo(a, b Combo, trump Suit) bool { return !stronger(a, b, trump) && !stronger(b, a, trump) }

// ApplyEights — четыре восьмёрки стирают комбинации соперников, кроме четвёрок.
func ApplyEights(all [][]Combo, hands [4][]Card) {
	for s := 0; s < 4; s++ {
		if !HasFour(hands[s], R8) {
			continue
		}
		for o := 0; o < 4; o++ {
			if Team(o) == Team(s) {
				continue
			}
			kept := all[o][:0]
			for _, c := range all[o] {
				if c.Kind == Four {
					kept = append(kept, c)
				}
			}
			all[o] = kept
		}
	}
}

// ResolveCombos решает, какая пара записывает комбинации: сравниваются лучшие
// комбинации пар; все комбинации победившей пары засчитываются, проигравшей — нет.
// При полном равенстве выигрывает игрок, ближайший слева от сдающего (firstSeat).
// Возвращает команду-победителя (-1 — комбинаций нет) и очки каждой пары.
func ResolveCombos(all [][]Combo, firstSeat int, trump Suit) (team int, points [2]int) {
	var best *Combo
	bestOrder := 99
	for k := 0; k < 4; k++ {
		s := (firstSeat + k) % 4
		for i := range all[s] {
			c := all[s][i]
			if best == nil || stronger(c, *best, trump) || (equalCombo(c, *best, trump) && k < bestOrder) {
				best, bestOrder = &all[s][i], k
			}
		}
	}
	if best == nil {
		return -1, points
	}
	team = Team(best.Seat)
	for s := 0; s < 4; s++ {
		if Team(s) == team {
			for _, c := range all[s] {
				points[team] += c.Points
			}
		}
	}
	return team, points
}
