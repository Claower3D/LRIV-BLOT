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

func TestCardValuesSumTo152(t *testing.T) {
	rng := rand.New(rand.NewPCG(1, 2))
	for _, tr := range []Suit{Spades, Hearts, Diamonds, Clubs} {
		sum := 0
		for _, c := range NewDeck(rng) {
			sum += Points(c, tr)
		}
		if sum != 152 {
			t.Fatalf("trump %v: sum %d, want 152", tr, sum)
		}
	}
	sum := 0
	for _, c := range NewDeck(rng) {
		sum += Points(c, NoTrump)
	}
	if sum != 152 { // в бое тузы по 19, валеты по 2: 4*(19+10+4+3+2) = 152
		t.Fatalf("boy sum %d", sum)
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
	// первым ходит место 3 → его терц старше при равенстве
	team, pts := ResolveCombos(all, 3)
	if team != 1 || pts[1] != 40 { // оба терца у пары 1-3
		t.Fatalf("team %d pts %v", team, pts)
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
	// ход в козырь — обязательно перебить
	d.Trick = []Played{{0, mustCard("AC")}}
	d.Turn = 1
	d.Hands[1] = cards(t, "7C", "9C", "8S")
	if got := d.LegalCards(1); !slices.Equal(got, cards(t, "9C")) {
		t.Fatalf("must overtrump, got %v", got)
	}
}

func mustCard(s string) Card { c, _ := ParseCard(s); return c }

// Сверка подсчёта с калькулятором на сайте (web/src/lib/blot.ts).
func TestScoringMatchesWebsite(t *testing.T) {
	cases := []struct {
		name         string
		value        int
		trump        Suit
		double       int
		bidderPts    int
		bc, dc       int
		capot        bool
		wantB, wantD int
	}{
		{"10 made", 10, Hearts, 0, 98, 20, 0, false, 22, 6},
		{"12 failed", 12, Spades, 0, 90, 0, 20, false, 0, 30},
		{"9 kontra made", 9, Hearts, 1, 95, 0, 0, false, 34, 0},
		{"boy 8 made", 8, NoTrump, 0, 90, 0, 0, false, 25, 7},
		{"kaput", 10, Hearts, 0, 162, 50, 0, true, 40, 0},
		{"exactly 80", 8, Hearts, 0, 80, 0, 0, false, 16, 8},
	}
	for _, c := range cases {
		d := &Deal{Contract: &Contract{Seat: 0, Value: c.value, Trump: c.trump, Double: c.double}}
		d.CardPts = [2]int{c.bidderPts, 162 - c.bidderPts}
		d.ComboPts = [2]int{c.bc, c.dc}
		d.TricksWon = [2]int{5, 3}
		if c.capot {
			d.TricksWon = [2]int{8, 0}
		}
		d.finish()
		if d.Result.Score[0] != c.wantB || d.Result.Score[1] != c.wantD {
			t.Errorf("%s: got %v, want [%d %d]", c.name, d.Result.Score, c.wantB, c.wantD)
		}
	}
}

// Тысячи партий бот против бота: ни одного недопустимого хода, инварианты сходятся.
func TestBotsPlayThousandsOfMatches(t *testing.T) {
	rng := rand.New(rand.NewPCG(42, 7))
	deals, made, contras, boys := 0, 0, 0, 0
	for g := 0; g < 2000; g++ {
		m := NewMatch(151, rng)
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
						if a, _, _ := d.BotBid(s); a == "contra" {
							if err := d.Contra(s); err != nil {
								t.Fatal(err)
							}
							contras++
							acted = true
						}
					}
				}
				if acted {
					continue
				}
				a, v, tr := d.BotBid(d.Turn)
				var err error
				switch a {
				case "bid":
					err = d.PlaceBid(d.Turn, v, tr)
				case "recontra":
					err = d.Recontra(d.Turn)
				default:
					err = d.Pass(d.Turn)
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
				if d.CardPts[0]+d.CardPts[1] != 162 {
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
			case PhaseRedeal:
				m.AfterDeal()
			}
		}
	}
	t.Logf("deals=%d made=%.0f%% contras=%d boy=%d", deals, 100*float64(made)/float64(deals), contras, boys)
}
