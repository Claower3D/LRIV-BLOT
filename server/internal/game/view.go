package game

import "github.com/lrivblot/server/internal/blot"

// Event — что только что произошло (для анимации на клиенте).
type Event struct {
	Kind   string `json:"kind"` // deal | bid | pass | contra | recontra | play | trick | deal_end | match_end | redeal
	Seat   int    `json:"seat"`
	Value  int    `json:"value,omitempty"`
	Trump  string `json:"trump,omitempty"`
	Card   string `json:"card,omitempty"`
	Team   int    `json:"team,omitempty"`
	Bid    string `json:"bid,omitempty"`    // вид заявки: normal | capot | kananch
	Reason string `json:"reason,omitempty"` // redeal: passes | sevens; match_end: reverse_capot | capot_contra
}

type PlayerView struct {
	Name  string `json:"name"`
	Bot   bool   `json:"bot"`
	Cards int    `json:"cards"`
	Team  int    `json:"team"`
}

type ContractView struct {
	Seat   int    `json:"seat"`
	Value  int    `json:"value"`
	Trump  string `json:"trump"` // S H D C, NT (бой) или AT (все козыря)
	Kind   string `json:"kind"`  // normal | capot | kananch
	Double int    `json:"double"`
	Capot  bool   `json:"capot"` // заявлен капут или кананч (для старых клиентов)
}

type LegalView struct {
	Cards       []blot.Card `json:"cards"`
	MinBid      int         `json:"minBid"` // 0 — заявлять нельзя
	MaxBid      int         `json:"maxBid"`
	CapotBid    int         `json:"capotBid"`   // мин. число для капута (0 — нельзя)
	KananchBid  int         `json:"kananchBid"` // мин. число для кананча, вне очереди (0 — нельзя)
	CanPass     bool        `json:"canPass"`
	CanContra   bool        `json:"canContra"`
	CanRecontra bool        `json:"canRecontra"`
}

// View — состояние стола глазами игрока: свою руку видит, чужие — только количество карт.
type View struct {
	T          string        `json:"t"` // "state"
	Event      *Event        `json:"event,omitempty"`
	Phase      string        `json:"phase"` // lobby | bidding | play | done | match_end
	You        int           `json:"you"`
	Dealer     int           `json:"dealer"`
	Turn       int           `json:"turn"`
	Players    [4]PlayerView `json:"players"`
	Hand       []blot.Card   `json:"hand"`
	Bids       []blot.Bid    `json:"bids"`
	Contract   *ContractView `json:"contract,omitempty"`
	Trick      []blot.Played `json:"trick"`
	LastTrick  []blot.Played `json:"lastTrick"`
	LastWinner int           `json:"lastWinner"`
	TricksWon  [2]int        `json:"tricksWon"`
	Combos     []blot.Combo  `json:"combos"`
	ComboTeam  int           `json:"comboTeam"`
	BelaSeat   int           `json:"belaSeat"`  // первый с блот-реблот (-1 — нет)
	BelaSeats  []int         `json:"belaSeats"` // все блот-реблот (во «всех козырях» их может быть несколько)
	EndedBy    string        `json:"endedBy,omitempty"`
	Result     *blot.Result  `json:"result,omitempty"`
	Scores     [2]int        `json:"scores"`
	Target     int           `json:"target"`
	Winner     int           `json:"winner"`
	Stake      int64         `json:"stake"`
	Prize      int64         `json:"prize"`             // сколько получит пара игрока за победу
	Balance    int64         `json:"balance,omitempty"` // баланс фишек после ставки/выигрыша (-1 не отправляется)
	Legal      LegalView     `json:"legal"`
}

func (t *Table) view() View {
	v := View{T: "state", Event: t.event, You: HumanSeat, Phase: "lobby", Winner: -1, LastWinner: -1, ComboTeam: -1, BelaSeat: -1,
		Hand: []blot.Card{}, Bids: []blot.Bid{}, Trick: []blot.Played{}, LastTrick: []blot.Played{}, Combos: []blot.Combo{}, BelaSeats: []int{}}
	for s := 0; s < 4; s++ {
		v.Players[s] = PlayerView{Name: t.names[s], Bot: s != HumanSeat, Team: blot.Team(s)}
	}
	v.Stake, v.Prize = t.stake, t.stake*WinMultiplier
	if t.balance >= 0 {
		v.Balance = t.balance
	}
	m := t.match
	if m == nil {
		return v
	}
	d := m.Deal
	v.Scores, v.Target, v.Winner, v.EndedBy = m.Scores, m.Target, m.Winner, m.EndedBy
	v.Phase, v.Dealer, v.Turn = string(d.Phase), d.Dealer, d.Turn
	if m.Winner >= 0 {
		v.Phase = "match_end"
	}
	for s := 0; s < 4; s++ {
		v.Players[s].Cards = len(d.Hands[s])
	}
	v.Hand = append(v.Hand, d.Hands[HumanSeat]...)
	v.Bids = append(v.Bids, d.Bids...)
	if c := d.Contract; c != nil {
		v.Contract = &ContractView{Seat: c.Seat, Value: c.Value, Trump: c.Trump.String(), Kind: string(c.Kind), Double: c.Double, Capot: c.Kind != blot.KindNormal}
	}
	v.Trick = append(v.Trick, d.Trick...)
	v.LastTrick = append(v.LastTrick, d.LastTrick...)
	v.LastWinner, v.TricksWon = d.LastWinner, d.TricksWon
	if d.Phase == blot.PhasePlay || d.Phase == blot.PhaseDone {
		// комбинации открываются после базара
		for s := 0; s < 4; s++ {
			v.Combos = append(v.Combos, d.Combos[s]...)
		}
		v.ComboTeam = d.ComboTeam
		v.BelaSeats = append(v.BelaSeats, d.BelaSeats...)
		if len(d.BelaSeats) > 0 {
			v.BelaSeat = d.BelaSeats[0]
		}
	}
	v.Result = d.Result

	if m.Winner < 0 {
		switch d.Phase {
		case blot.PhaseBidding:
			if d.AwaitingRecontra() {
				v.Legal.CanRecontra = d.CanRecontra(HumanSeat)
				v.Legal.CanPass = v.Legal.CanRecontra && d.Contract.Seat == HumanSeat
			} else {
				if d.Turn == HumanSeat {
					v.Legal.MinBid = d.MinBidFor(blot.KindNormal)
					v.Legal.CapotBid = d.MinBidFor(blot.KindCapot)
					v.Legal.CanPass = true
				}
				v.Legal.KananchBid = d.MinBidFor(blot.KindKananch) // вне очереди
				v.Legal.MaxBid = blot.MaxBid
			}
			v.Legal.CanContra = d.CanContra(HumanSeat)
		case blot.PhasePlay:
			v.Legal.Cards = d.LegalCards(HumanSeat)
		}
	}
	if v.Legal.Cards == nil {
		v.Legal.Cards = []blot.Card{}
	}
	return v
}
