package blot

import "math/rand/v2"

// DefaultTarget — до скольких очков идёт партия.
const DefaultTarget = 355

// Match — партия из нескольких раздач до целевой суммы (355).
type Match struct {
	Target  int
	Scores  [2]int
	Dealer  int
	Deal    *Deal
	History []Result
	Winner  int    // -1, пока партия идёт
	EndedBy string // "" — по очкам, "reverse_capot" — обратный капут, "capot_contra" — капут с контрой
	rng     *rand.Rand
}

func NewMatch(target int, rng *rand.Rand) *Match {
	if target <= 0 {
		target = DefaultTarget
	}
	m := &Match{Target: target, Winner: -1, rng: rng, Dealer: rng.IntN(4)}
	m.Deal = NewDeal(m.Dealer, rng)
	return m
}

// AfterDeal — вызвать, когда раздача закончилась (Done или Redeal).
// Записывает очки и начинает следующую раздачу, если партия не окончена.
func (m *Match) AfterDeal() {
	switch m.Deal.Phase {
	case PhaseRedeal:
		m.Dealer = next(m.Dealer) // пересдаёт следующий игрок
		m.Deal = NewDeal(m.Dealer, m.rng)
		return
	case PhaseDone:
	default:
		return
	}
	r := *m.Deal.Result
	m.History = append(m.History, r)
	m.Scores[0] += r.Score[0]
	m.Scores[1] += r.Score[1]
	switch {
	case r.ReverseCapot:
		// обратный капут: пара, взявшая базар, сразу проигрывает партию
		m.Winner, m.EndedBy = 1-r.BidderTeam, "reverse_capot"
	case r.EndsMatch:
		m.Winner, m.EndedBy = r.BidderTeam, "capot_contra"
	case m.Scores[0] >= m.Target || m.Scores[1] >= m.Target:
		switch {
		case m.Scores[0] > m.Scores[1]:
			m.Winner = 0
		case m.Scores[1] > m.Scores[0]:
			m.Winner = 1
		}
		// при равенстве играем ещё раздачу
	}
	if m.Winner < 0 {
		// новая раздача; если у кого-то четыре семёрки, она сразу в фазе Redeal —
		// стол покажет это игрокам и пересдаст
		m.Dealer = next(m.Dealer)
		m.Deal = NewDeal(m.Dealer, m.rng)
	}
}
