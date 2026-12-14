package blot

import "slices"

// Простой, но разумный бот. Он видит только свою руку и открытые карты на столе.

// estimate — примерно сколько очков пара возьмёт с этим контрактом.
func estimate(hand []Card, trump Suit) int {
	est := 0
	trumps := 0
	for _, c := range hand {
		if IsTrump(c, trump) {
			trumps++
			switch c.Rank {
			case RJ:
				est += 32
			case R9:
				if slices.Contains(hand, Card{c.Suit, RJ}) {
					est += 24
				} else {
					est += 12
				}
			case RA:
				est += 12
			case R10:
				est += 8
			default:
				est += 4
			}
			continue
		}
		switch c.Rank {
		case RA:
			if trump == NoTrump {
				est += 28
			} else {
				est += 16
			}
		case R10:
			if slices.Contains(hand, Card{c.Suit, RA}) {
				est += 11
			} else {
				est += 3
			}
		}
	}
	switch {
	case trump >= 0 && trumps < 3:
		est -= 15 // мало козырей — опасно заказывать
	case trump == AllTrumps:
		est -= 45 // во «всех козырях» без валетов не выиграть
	}
	for _, cb := range FindCombos(0, hand, trump) {
		est += cb.Points
	}
	return est + 28 // вклад партнёра в среднем
}

// capotChance — уверенность, что пара возьмёт все взятки (очень сильная рука).
func capotChance(hand []Card, trump Suit) bool {
	if trump < 0 {
		return false
	}
	strong := 0
	for _, c := range hand {
		if (c.Suit == trump && (c.Rank == RJ || c.Rank == R9 || c.Rank == RA)) || (c.Suit != trump && c.Rank == RA) {
			strong++
		}
	}
	return strong >= 7
}

// BotBid — что бот говорит в базаре.
func (d *Deal) BotBid(seat int) (action string, value int, trump Suit, kind Kind) {
	hand := d.Hands[seat]
	if d.awaitRe {
		if d.CanRecontra(seat) && estimate(hand, d.Contract.Trump) >= d.Contract.Value*10+40 && d.Contract.Kind == KindNormal {
			return "recontra", 0, 0, ""
		}
		return "pass", 0, 0, ""
	}
	// контра: соперник заказал, а у нас его старшие козыри (или против капута — туз)
	if d.CanContra(seat) {
		c := d.Contract
		strong := 0
		for _, x := range hand {
			if IsTrump(x, c.Trump) && (x.Rank == RJ || x.Rank == R9) {
				strong++
			}
			if c.Trump == NoTrump && x.Rank == RA {
				strong++
			}
		}
		if (c.Kind == KindNormal && strong >= 2 && c.Value >= 10) || (c.Kind != KindNormal && strong >= 1) {
			return "contra", 0, 0, ""
		}
	}
	if seat != d.Turn {
		return "", 0, 0, ""
	}
	best, bestTrump := 0, Spades
	for s := Spades; s <= Clubs; s++ {
		if e := estimate(hand, s); e > best {
			best, bestTrump = e, s
		}
	}
	if e := estimate(hand, NoTrump) - 20; e > best {
		best, bestTrump = e, NoTrump
	}
	if e := estimate(hand, AllTrumps); e > best+40 {
		best, bestTrump = e, AllTrumps
	}
	if capotChance(hand, bestTrump) {
		if min := d.MinBidFor(KindCapot); min > 0 && min <= 16 {
			return "bid", min, bestTrump, KindCapot
		}
	}
	maxBid := best / 10
	if maxBid > TotalSai(bestTrump) {
		maxBid = TotalSai(bestTrump)
	}
	min := d.MinBidFor(KindNormal)
	partnerHolds := d.Contract != nil && Team(d.Contract.Seat) == Team(seat)
	switch {
	case min == 0 || maxBid < min:
		return "pass", 0, 0, ""
	case partnerHolds && maxBid < min+2: // не перебиваем партнёра без запаса
		return "pass", 0, 0, ""
	}
	return "bid", min, bestTrump, KindNormal
}

// BotCard — каким ходом бот кладёт карту.
func (d *Deal) BotCard(seat int) Card {
	legal := d.LegalCards(seat)
	tr := d.Contract.Trump
	isT := func(c Card) bool { return tr >= 0 && c.Suit == tr }
	cheapest := func(cs []Card) Card {
		return slices.MinFunc(cs, func(a, b Card) int {
			if pa, pb := Points(a, tr), Points(b, tr); pa != pb {
				return pa - pb
			}
			return Power(a, tr) - Power(b, tr)
		})
	}
	richest := func(cs []Card) Card {
		return slices.MaxFunc(cs, func(a, b Card) int {
			// козыри при сбросе бережём
			ta, tb := isT(a), isT(b)
			if ta != tb {
				if ta {
					return -1
				}
				return 1
			}
			return Points(a, tr) - Points(b, tr)
		})
	}
	if len(legal) == 1 {
		return legal[0]
	}
	// партнёр заказал кананч — все взятки должен взять он сам
	kananchPartner := d.Contract.Kind == KindKananch && d.Contract.Seat != seat && Team(d.Contract.Seat) == Team(seat)

	// первый ход во взятке
	if len(d.Trick) == 0 {
		myTeamDeclared := Team(d.Contract.Seat) == Team(seat)
		if tr >= 0 && myTeamDeclared {
			for _, c := range legal {
				if c.Suit == tr && c.Rank == RJ {
					return c // вытягиваем козыри старшим
				}
			}
		}
		if tr == AllTrumps {
			for _, c := range legal {
				if c.Rank == RJ {
					return c
				}
			}
		}
		for _, c := range legal {
			if c.Rank == RA && !isT(c) && tr != AllTrumps {
				return c
			}
		}
		var plain []Card
		for _, c := range legal {
			if !isT(c) {
				plain = append(plain, c)
			}
		}
		if len(plain) > 0 {
			return cheapest(plain)
		}
		return cheapest(legal)
	}

	w, _ := d.winning()
	lead := d.Trick[0].Card.Suit
	last := len(d.Trick) == 3
	if Team(w.Seat) == Team(seat) {
		if kananchPartner {
			return cheapest(legal)
		}
		// взятка у партнёра: если она надёжна — добавим очков, иначе сбросим мелочь
		safe := last || (IsTrump(w.Card, tr) && Power(w.Card, tr) >= 5) || (!IsTrump(w.Card, tr) && w.Card.Rank == RA)
		if safe {
			return richest(legal)
		}
		return cheapest(legal)
	}
	if kananchPartner {
		return cheapest(legal) // бьёт только сам заказавший
	}
	var winners []Card
	for _, c := range legal {
		if Beats(c, w.Card, lead, tr) {
			winners = append(winners, c)
		}
	}
	if len(winners) > 0 {
		trickPts := 0
		for _, p := range d.Trick {
			trickPts += Points(p.Card, tr)
		}
		if last || trickPts >= 10 || len(d.Trick) >= 2 || d.Contract.Kind != KindNormal {
			return slices.MinFunc(winners, func(a, b Card) int { // берём самой дешёвой из бьющих
				if ta, tb := isT(a), isT(b); ta != tb {
					if ta {
						return 1
					}
					return -1
				}
				return Power(a, tr) - Power(b, tr)
			})
		}
	}
	return cheapest(legal)
}
