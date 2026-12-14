package blot

import (
	"math/rand/v2"
	"slices"
	"testing"
)

func cards(t *testing.T, codes ...string) []Card {
	t.Helper()
	var out []Card
	for _, s := range codes {
		c, err := ParseCard(s)
		if err != nil {
			t.Fatal(err)
		}
		out = append(out, c)
	}
	return out
}

func TestCardValues(t *testing.T) {
	rng := rand.New(rand.NewPCG(1, 2))
	for _, tr := range []Suit{Spades, Hearts, Diamonds, Clubs, NoTrump} {
		sum := 0
		for _, c := range NewDeck(rng) {
			sum += Points(c, tr)
		}
		if sum != 152 {
			t.Fatalf("contract %v: sum %d, want 152", tr, sum)
		}
	}
	sum := 0
	for _, c := range NewDeck(rng) {
		sum += Points(c, AllTrumps)
	}
	if sum != 252 { // все козыря: 4 × (20+15+11+10+4+3)
		t.Fatalf("all trumps sum %d, want 252", sum)
	}
}

func TestBeats(t *testing.T) {
	c := func(s string) Card { x, _ := ParseCard(s); return x }
	if !Beats(c("JC"), c("AC"), Clubs, Clubs) {
		t.Error("trump jack must beat trump ace")
	}
	if !Beats(c("9C"), c("AC"), Clubs, Clubs) {
		t.Error("trump nine must beat trump ace")
	}
	if !Beats(c("7C"), c("AH"), Hearts, Clubs) {
		t.Error("any trump beats plain ace")
	}
	if Beats(c("AS"), c("7H"), Hearts, Clubs) {
		t.Error("off-suit plain card never wins")
	}
	if !Beats(c("TH"), c("KH"), Hearts, Clubs) {
		t.Error("ten beats king in plain suit")
	}
}

func TestCombos(t *testing.T) {
	h := cards(t, "7H", "8H", "9H", "JS", "JC", "JD", "JH", "AS")
	cs := FindCombos(0, h, Clubs)
	kinds := map[ComboKind]int{}
	for _, c := range cs {
		kinds[c.Kind] = c.Points
	}
	if kinds[Four] != 200 || kinds[Terz] != 20 {
		t.Fatalf("got %+v", kinds)
	}
	if cs[0].Kind != Four {
		t.Fatal("four of a kind must be strongest")
	}
	// пятёрка подряд — сотня
	h2 := cards(t, "TD", "JD", "QD", "KD", "AD", "7S", "8C", "9H")
	if c := FindCombos(1, h2, Clubs); len(c) != 1 || c[0].Points != 100 {
		t.Fatalf("hundred: %+v", c)
	}
}

func TestResolveCombosTieGoesToEarlierSeat(t *testing.T) {
	all := [][]Combo{
		nil,
		FindCombos(1, cards(t, "7H", "8H", "9H"), Clubs),
		nil,
		FindCombos(3, cards(t, "7S", "8S", "9S"), Clubs),
	}
	team, pts := ResolveCombos(all, 3, Clubs)
	if team != 1 || pts[1] != 40 { // оба терца у пары 1-3
		t.Fatalf("team %d pts %v", team, pts)
	}
}

func TestComboPriority(t *testing.T) {
	// четвёрка десяток (100) сильнее сотни подряд (100)
	all := [][]Combo{
		FindCombos(0, cards(t, "9D", "TD", "JD", "QD", "KD"), Spades),
		FindCombos(1, cards(t, "TS", "TH", "TD", "TC"), Spades),
		nil, nil,
	}
	if team, _ := ResolveCombos(all, 0, Spades); team != 1 {
		t.Fatal("four must beat a hundred of equal value")
	}
	// при равных очках решает старшая верхняя карта
	all = [][]Combo{
		FindCombos(0, cards(t, "7D", "8D", "9D"), Spades),
		FindCombos(1, cards(t, "QH", "KH", "AH"), Spades),
		nil, nil,
	}
	if team, _ := ResolveCombos(all, 0, Spades); team != 1 {
		t.Fatal("higher top card wins")
	}
	// равные — козырная масть
	all = [][]Combo{
		FindCombos(0, cards(t, "QD", "KD", "AD"), Spades),
		FindCombos(1, cards(t, "QS", "KS", "AS"), Spades),
		nil, nil,
	}
	if team, _ := ResolveCombos(all, 0, Spades); team != 1 {
		t.Fatal("trump sequence wins a tie")
	}
	// бой: четвёрка тузов 190, валетов 100, девяток 0
	if FourValue(RA, NoTrump) != 190 || FourValue(RJ, NoTrump) != 100 || FourValue(R9, NoTrump) != 0 {
		t.Fatal("boy four values")
	}
	if FourValue(R9, AllTrumps) != 150 || FourValue(R9, Hearts) != 140 {
		t.Fatal("nine fours")
	}
	// бой: десятки старше королей при равной стоимости
	all = [][]Combo{
		FindCombos(0, cards(t, "KS", "KH", "KD", "KC"), NoTrump),
		FindCombos(1, cards(t, "TS", "TH", "TD", "TC"), NoTrump),
		nil, nil,
	}
	if team, _ := ResolveCombos(all, 0, NoTrump); team != 1 {
		t.Fatal("boy: tens beat kings")
	}
}

func TestFourEightsEraseOpponentSequences(t *testing.T) {
	var hands [4][]Card
	hands[0] = cards(t, "8S", "8H", "8D", "8C", "AS")
	hands[1] = cards(t, "7H", "8H", "9H", "QS", "QH", "QD", "QC")
	all := make([][]Combo, 4)
	for s := 0; s < 4; s++ {
		all[s] = FindCombos(s, hands[s], Clubs)
	}
	ApplyEights(all, hands)
	if len(all[1]) != 1 || all[1][0].Kind != Four {
		t.Fatalf("only the four must survive: %+v", all[1])
	}
}

func TestFourSevensRedeal(t *testing.T) {
	for seed := uint64(0); seed < 20000; seed++ {
		d := NewDeal(0, rand.New(rand.NewPCG(seed, 1)))
		has := false
		for s := 0; s < 4; s++ {
			has = has || HasFour(d.Hands[s], R7)
		}
		if has != (d.Phase == PhaseRedeal) {
			t.Fatalf("seed %d: sevens=%v phase=%s", seed, has, d.Phase)
		}
		if has {
			return
		}
	}
	t.Fatal("no deal with four sevens found")
}

func TestBidding(t *testing.T) {
	d := &Deal{Phase: PhaseBidding, Dealer: 3, Turn: 0}
	for s := 0; s < 4; s++ {
		d.Hands[s] = cards(t, "7S", "8S")
	}
	must := func(err error) {
		t.Helper()
		if err != nil {
			t.Fatal(err)
		}
	}
	must(d.PlaceBid(0, 9, Hearts, KindNormal))
	if d.PlaceBid(1, 9, Spades, KindNormal) == nil {
		t.Fatal("bid must be higher")
	}
	must(d.PlaceBid(1, 9, AllTrumps, KindCapot)) // капут перебивает обычную заявку
	if d.PlaceBid(2, 20, Spades, KindNormal) == nil {
		t.Fatal("after capot only capot/kananch")
	}
	if d.PlaceBid(2, 9, Spades, KindCapot) == nil {
		t.Fatal("capot must be higher than capot")
	}
	must(d.PlaceBid(0, 9, Spades, KindKananch)) // кананч — вне очереди
	if d.Turn != 1 {
		t.Fatal("turn passes to the left of kananch")
	}
	if d.PlaceBid(1, 12, Spades, KindCapot) == nil {
		t.Fatal("after kananch only kananch")
	}
	for i := 0; i < 3; i++ {
		must(d.Pass(d.Turn))
	}
	if d.Phase != PhaseBidding {
		t.Fatal("bidding ends after 4 passes, not 3")
	}
	must(d.Pass(d.Turn))
	if d.Phase != PhasePlay || d.Contract.Kind != KindKananch || d.Contract.Seat != 0 {
		t.Fatalf("contract %+v phase %s", d.Contract, d.Phase)
	}

	// контра останавливает базар, реконтру может сказать партнёр заказчика
	d = &Deal{Phase: PhaseBidding, Dealer: 3, Turn: 0}
	must(d.PlaceBid(0, 10, Clubs, KindNormal))
	must(d.Contra(3))
	if d.MinBidFor(KindNormal) != 0 || d.MinBidFor(KindKananch) != 0 {
		t.Fatal("no bids after contra")
	}
	if d.CanRecontra(1) || !d.CanRecontra(2) {
		t.Fatal("only bidder team may recontra")
	}
	must(d.Recontra(2))
	if d.Contract.Multiplier() != 4 || d.Phase != PhasePlay {
		t.Fatal("recontra ×4")
	}

	// 4 паса без заявок — пересдача
	d = &Deal{Phase: PhaseBidding, Dealer: 3, Turn: 0}
	for i := 0; i < 4; i++ {
		must(d.Pass(d.Turn))
	}
	if d.Phase != PhaseRedeal {
		t.Fatal("4 opening passes → redeal")
	}
}

func TestFollowSuitAndTrumpRules(t *testing.T) {
	d := &Deal{Phase: PhasePlay, Contract: &Contract{Seat: 0, Value: 8, Trump: Clubs}}
	d.Hands[1] = cards(t, "AH", "7C", "JC", "8S")
	d.Trick = []Played{{0, mustCard("KH")}}
	d.Turn = 1
	if got := d.LegalCards(1); !slices.Equal(got, cards(t, "AH")) {
		t.Fatalf("must follow suit, got %v", got)
	}
	// нет масти, взятку держит соперник → бить козырем
	d.Hands[1] = cards(t, "7C", "JC", "8S")
	if got := d.LegalCards(1); len(got) != 2 || got[0].Suit != Clubs {
		t.Fatalf("must trump, got %v", got)
	}
	// нет масти, взятку держит партнёр → любая
	d.Hands[2] = cards(t, "7C", "8S")
	d.Trick = []Played{{0, mustCard("KH")}, {1, mustCard("7H")}}
	d.Turn = 2
	if got := d.LegalCards(2); len(got) != 2 {
		t.Fatalf("partner winning → free, got %v", got)
	}
	// ход в козырь — масть класть любую, перебивать не обязательно
	d.Trick = []Played{{0, mustCard("AC")}}
	d.Turn = 1
	d.Hands[1] = cards(t, "7C", "9C", "8S")
	if got := d.LegalCards(1); len(got) != 2 {
		t.Fatalf("follow trump with any trump, got %v", got)
	}
	// нет масти, соперник уже перебил козырем: старше — обязательно, нечем старше — всё равно козырь
	d.Trick = []Played{{0, mustCard("AH")}, {1, mustCard("9C")}}
	d.Turn = 2
	d.Hands[2] = cards(t, "JC", "7C", "8S")
	d.Contract.Seat = 1
	if got := d.LegalCards(2); !slices.Equal(got, cards(t, "JC")) {
		t.Fatalf("must overtrump, got %v", got)
	}
	d.Hands[2] = cards(t, "8C", "7C", "8S")
	if got := d.LegalCards(2); len(got) != 2 || got[0].Suit != Clubs || got[1].Suit != Clubs {
		t.Fatalf("must still trump lower, got %v", got)
	}
	// все козыря: нет масти — любая карта; в масти бьёт сила козыря
	d.Contract.Trump = AllTrumps
	d.Trick = []Played{{0, mustCard("AH")}}
	d.Turn = 1
	d.Hands[1] = cards(t, "JC", "8S")
	if got := d.LegalCards(1); len(got) != 2 {
		t.Fatalf("all trumps: void → any, got %v", got)
	}
	if !Beats(mustCard("9H"), mustCard("AH"), Hearts, AllTrumps) || Beats(mustCard("JC"), mustCard("7H"), Hearts, AllTrumps) {
		t.Fatal("all trumps beats")
	}
}

func mustCard(s string) Card { c, _ := ParseCard(s); return c }

// Сверка подсчёта с правилами (и калькулятором на сайте, web/src/lib/blot.ts).
func TestScoring(t *testing.T) {
	cases := []struct {
		name         string
		value        int
		trump        Suit
		kind         Kind
		double       int
		bidderPts    int
		bc, dc       int
		tricks       [2]int
		seat0Tricks  int
		wantB, wantD int
		made, ends   bool
	}{
		{"10 made", 10, Hearts, KindNormal, 0, 98, 20, 0, [2]int{5, 3}, 3, 22, 6, true, false},
		{"12 failed", 12, Spades, KindNormal, 0, 90, 0, 20, [2]int{5, 3}, 3, 0, 30, false, false},
		{"9 contra made", 9, Hearts, KindNormal, 1, 95, 0, 0, [2]int{5, 3}, 3, 34, 0, true, false},
		{"boy 8 made", 8, NoTrump, KindNormal, 0, 90, 0, 0, [2]int{5, 3}, 3, 17, 7, true, false},
		{"exactly 80", 8, Hearts, KindNormal, 0, 80, 0, 0, [2]int{5, 3}, 3, 16, 8, true, false},
		{"capot by tricks", 10, Hearts, KindNormal, 0, 162, 50, 0, [2]int{8, 0}, 4, 40, 0, true, false},
		{"all trumps 15", 15, AllTrumps, KindNormal, 0, 170, 0, 0, [2]int{5, 3}, 3, 32, 9, true, false},
		{"capot declared", 10, Hearts, KindCapot, 0, 162, 0, 0, [2]int{8, 0}, 5, 35, 0, true, false},
		{"capot contra ends match", 10, Hearts, KindCapot, 1, 162, 0, 0, [2]int{8, 0}, 5, 45, 0, true, true},
		{"capot failed", 10, Hearts, KindCapot, 0, 150, 0, 0, [2]int{7, 1}, 5, 0, 35, false, false},
		{"kananch", 10, Hearts, KindKananch, 0, 162, 0, 0, [2]int{8, 0}, 8, 45, 0, true, false},
		{"kananch partner took one", 10, Hearts, KindKananch, 0, 162, 0, 0, [2]int{8, 0}, 7, 0, 45, false, false},
		{"all trumps capot", 10, AllTrumps, KindCapot, 0, 262, 0, 0, [2]int{8, 0}, 4, 45, 0, true, false},
		{"all trumps kananch", 10, AllTrumps, KindKananch, 0, 262, 0, 0, [2]int{8, 0}, 8, 55, 0, true, false},
	}
	for _, c := range cases {
		total := 162
		if c.trump == AllTrumps {
			total = 262
		}
		d := &Deal{Contract: &Contract{Seat: 0, Value: c.value, Trump: c.trump, Kind: c.kind, Double: c.double}}
		d.CardPts = [2]int{c.bidderPts, total - c.bidderPts}
		d.ComboPts = [2]int{c.bc, c.dc}
		d.TricksWon = c.tricks
		d.SeatTricks = [4]int{c.seat0Tricks, c.tricks[1], c.tricks[0] - c.seat0Tricks, 0}
		d.finish()
		r := d.Result
		if r.Score[0] != c.wantB || r.Score[1] != c.wantD || r.Made != c.made || r.EndsMatch != c.ends {
			t.Errorf("%s: got %v made=%v ends=%v, want [%d %d] made=%v ends=%v", c.name, r.Score, r.Made, r.EndsMatch, c.wantB, c.wantD, c.made, c.ends)
		}
	}
}

func TestReverseCapotLosesMatch(t *testing.T) {
	rng := rand.New(rand.NewPCG(3, 4))
	m := NewMatch(0, rng)
	if m.Target != 355 {
		t.Fatal("default target 355")
	}
	d := &Deal{Phase: PhaseDone, Contract: &Contract{Seat: 1, Value: 8, Trump: Hearts}}
	d.CardPts = [2]int{162, 0}
	d.TricksWon = [2]int{8, 0}
	d.SeatTricks = [4]int{4, 0, 4, 0}
	d.finish()
	m.Deal = d
	m.AfterDeal()
	if !d.Result.ReverseCapot || m.Winner != 0 || m.EndedBy != "reverse_capot" {
		t.Fatalf("reverse capot: winner %d %+v", m.Winner, d.Result)
	}
}

// Тысячи партий бот против бота: ни одного недопустимого хода, инварианты сходятся.
func TestBotsPlayThousandsOfMatches(t *testing.T) {
	rng := rand.New(rand.NewPCG(42, 7))
	deals, made, contras, boys, alls, capots, ended := 0, 0, 0, 0, 0, 0, 0
	for g := 0; g < 2000; g++ {
		m := NewMatch(0, rng)
		for steps := 0; m.Winner < 0; steps++ {
			if steps > 100000 {
				t.Fatal("match does not finish")
			}
			d := m.Deal
			switch d.Phase {
			case PhaseBidding:
				acted := false
				// сначала даём шанс контры игрокам вне очереди
				for s := 0; s < 4 && !acted; s++ {
					if d.CanContra(s) {
						if a, _, _, _ := d.BotBid(s); a == "contra" {
							if err := d.Contra(s); err != nil {
								t.Fatal(err)
							}
							contras++
							acted = true
						}
					}
				}
				// иногда кто-то рискует: капут в свой ход или кананч вне очереди
				if rng.IntN(60) == 0 {
					seat := rng.IntN(4)
					if d.CanBid(seat, KindKananch) {
						if err := d.PlaceBid(seat, d.MinBidFor(KindKananch), Suit(rng.IntN(6)-2), KindKananch); err != nil {
							t.Fatal(err)
						}
						continue
					}
				}
				if rng.IntN(40) == 0 && d.CanBid(d.Turn, KindCapot) {
					if err := d.PlaceBid(d.Turn, d.MinBidFor(KindCapot), Suit(rng.IntN(6)-2), KindCapot); err != nil {
						t.Fatal(err)
					}
					continue
				}
				if acted {
					continue
				}
				s := d.Turn
				if d.AwaitingRecontra() {
					s = d.Contract.Seat
				}
				a, v, tr, kind := d.BotBid(s)
				var err error
				switch a {
				case "bid":
					err = d.PlaceBid(s, v, tr, kind)
				case "recontra":
					err = d.Recontra(s)
				default:
					err = d.Pass(s)
				}
				if err != nil {
					t.Fatalf("bid %s: %v", a, err)
				}
			case PhasePlay:
				s := d.Turn
				legal := d.LegalCards(s)
				if len(legal) == 0 {
					t.Fatal("no legal cards")
				}
				c := d.BotCard(s)
				if !slices.Contains(legal, c) {
					t.Fatalf("bot played illegal %v", c)
				}
				if _, err := d.Play(s, c); err != nil {
					t.Fatal(err)
				}
			case PhaseDone:
				total := 162
				if d.Contract.Trump == AllTrumps {
					total = 262
					alls++
				}
				if d.Contract.Kind != KindNormal {
					capots++
				}
				if d.CardPts[0]+d.CardPts[1] != total {
					t.Fatalf("card points %v", d.CardPts)
				}
				if d.TricksWon[0]+d.TricksWon[1] != 8 {
					t.Fatal("tricks != 8")
				}
				for s := 0; s < 4; s++ {
					if len(d.Hands[s]) != 0 {
						t.Fatal("cards left in hand")
					}
				}
				deals++
				if d.Result.Made {
					made++
				}
				if d.Contract.Trump == NoTrump {
					boys++
				}
				m.AfterDeal()
				if m.EndedBy != "" {
					ended++
				}
			case PhaseRedeal:
				m.AfterDeal()
			}
		}
	}
	t.Logf("ended early=%d", ended)
	t.Logf("deals=%d made=%.0f%% contras=%d boy=%d allTrumps=%d capot/kananch=%d", deals, 100*float64(made)/float64(deals), contras, boys, alls, capots)
}
