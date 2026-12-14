package blot

import "math/rand/v2"

// Match — партия из нескольких раздач до заданной суммы (101, 151, 201, 301).
type Match struct {
	Target  int
	Scores  [2]int
	Dealer  int
	Deal    *Deal
	History []Result
	Winner  int // -1, пока партия идёт
	rng     *rand.Rand
}

func NewMatch(target int, rng *rand.Rand) *Match {
	m := &Match{Target: target, Winner: -1, rng: rng, Dealer: rng.IntN(4)}
	m.Deal = NewDeal(m.Dealer, rng)
	return m
}

// AfterDeal — вызвать, когда раздача закончилась (Done или Redeal).
// Записывает очки и начинает следующую раздачу, если партия не окончена.
func (m *Match) AfterDeal() {
	switch m.Deal.Phase {
	case PhaseRedeal:
		m.Dealer = next(m.Dealer)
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
	if m.Scores[0] >= m.Target || m.Scores[1] >= m.Target {
		switch {
		case m.Scores[0] > m.Scores[1]:
			m.Winner = 0
		case m.Scores[1] > m.Scores[0]:
			m.Winner = 1
		}
		// при равенстве играем ещё раздачу
	}
	if m.Winner < 0 {
		m.Dealer = next(m.Dealer)
		m.Deal = NewDeal(m.Dealer, m.rng)
	}
}
