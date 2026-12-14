package blot

import "sort"

type ComboKind string

const (
	Terz    ComboKind = "terz"    // 3 подряд — 20
	Fifty   ComboKind = "fifty"   // 4 подряд — 50
	Hundred ComboKind = "hundred" // 5+ подряд — 100
	Four    ComboKind = "four"    // каре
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

func fourValue(r Rank, trump Suit) int {
	if trump == NoTrump {
		switch r {
		case RA:
			return 190
		case R10, RK, RQ, RJ:
			return 100
		}
		return 0
	}
	switch r {
	case RJ:
		return 200
	case R9:
		return 140
	case RA:
		return 110
	case R10, RK, RQ:
		return 100
	}
	return 0
}

// FindCombos — все комбинации на руке игрока (каре и последовательности).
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
			if v := fourValue(r, trump); v > 0 {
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
				c := Combo{Seat: seat, length: n, top: ranks[i-1], trump: trump != NoTrump && s == trump}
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
	sort.Slice(out, func(i, j int) bool { return stronger(out[i], out[j]) })
	return out
}

// stronger — сравнение двух комбинаций без учёта места игрока:
// каре старше последовательности; дальше очки, длина, старшая карта, козырная масть.
func stronger(a, b Combo) bool {
	if (a.Kind == Four) != (b.Kind == Four) {
		return a.Kind == Four
	}
	if a.Points != b.Points {
		return a.Points > b.Points
	}
	if a.length != b.length {
		return a.length > b.length
	}
	if a.top != b.top {
		return a.top > b.top
	}
	return a.trump && !b.trump
}

func equalCombo(a, b Combo) bool { return !stronger(a, b) && !stronger(b, a) }

// ResolveCombos решает, какая пара записывает комбинации: у кого самая сильная.
// При полном равенстве выигрывает игрок, который ходит раньше (ближе к сдающему по ходу).
// Возвращает команду-победителя (-1 — комбинаций нет) и очки каждой пары.
func ResolveCombos(all [][]Combo, firstSeat int) (team int, points [2]int) {
	var best *Combo
	bestOrder := 99
	for s := 0; s < 4; s++ {
		order := (s - firstSeat + 4) % 4
		for i := range all[s] {
			c := all[s][i]
			if best == nil || stronger(c, *best) || (equalCombo(c, *best) && order < bestOrder) {
				best, bestOrder = &all[s][i], order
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
