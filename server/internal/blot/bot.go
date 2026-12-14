package blot

import "slices"

// Простой, но разумный бот. Он видит только свою руку и открытые карты на столе.

// estimate — примерно сколько малых очков пара возьмёт с этим козырем.
func estimate(hand []Card, trump Suit) int {
	est := 0
	trumps := 0
	for _, c := range hand {
		if trump != NoTrump && c.Suit == trump {
			trumps++
			switch c.Rank {
			case RJ:
				est += 32
			case R9:
				est += 22
			case RA:
				est += 14
			case R10:
				est += 10
			default:
				est += 6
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
	if trump != NoTrump && trumps < 3 {
		est -= 15 // мало козырей — опасно заказывать
	}
	for _, cb := range FindCombos(0, hand, trump) {
		est += cb.Points
	}
	return est + 28 // вклад партнёра в среднем
}

// BotBid — что бот говорит в базаре: заявку (value>0), контру/реконтру или пас.
func (d *Deal) BotBid(seat int) (action string, value int, trump Suit) {
	hand := d.Hands[seat]
	if d.awaitRe {
		if estimate(hand, d.Contract.Trump) >= d.Contract.Value*10+30 {
			return "recontra", 0, 0
		}
		return "pass", 0, 0
	}
	// контра: соперник заказал, а у нас его старшие козыри
	if d.CanContra(seat) && d.Contract.Trump != NoTrump {
		tr := d.Contract.Trump
		strong := 0
		for _, c := range hand {
			if c.Suit == tr && (c.Rank == RJ || c.Rank == R9 || c.Rank == RA) {
				strong++
			}
		}
		if strong >= 2 && d.Contract.Value >= 10 {
			return "contra", 0, 0
		}
	}
	if seat != d.Turn {
		return "", 0, 0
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
	maxBid := best / 10
	if maxBid > 16 {
		maxBid = 16
	}
	min := d.MinNextBid()
	partnerHolds := d.Contract != nil && Team(d.Contract.Seat) == Team(seat)
	switch {
	case min == 0 || maxBid < min:
		return "pass", 0, 0
	case partnerHolds && maxBid < min+2: // не перебиваем партнёра без запаса
		return "pass", 0, 0
	}
	return "bid", min, bestTrump
}

// BotCard — каким ходом бот кладёт карту.
func (d *Deal) BotCard(seat int) Card {
	legal := d.LegalCards(seat)
	tr := d.Contract.Trump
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
			ta, tb := a.Suit == tr, b.Suit == tr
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

	// первый ход во взятке
	if len(d.Trick) == 0 {
		myTeamDeclared := Team(d.Contract.Seat) == Team(seat)
		if tr != NoTrump && myTeamDeclared {
			for _, c := range legal {
				if c.Suit == tr && c.Rank == RJ {
					return c // вытягиваем козыри старшим
				}
			}
		}
		for _, c := range legal {
			if c.Rank == RA && c.Suit != tr {
				return c
			}
		}
		var plain []Card
		for _, c := range legal {
			if c.Suit != tr {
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
		// взятка у партнёра: если она надёжна — добавим очков, иначе сбросим мелочь
		safe := last || (w.Card.Suit == tr && Power(w.Card, tr) >= 5) || (w.Card.Suit != tr && w.Card.Rank == RA)
		if safe {
			return richest(legal)
		}
		return cheapest(legal)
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
		if last || trickPts >= 10 || len(d.Trick) >= 2 {
			return slices.MinFunc(winners, func(a, b Card) int { // берём самой дешёвой из бьющих
				if ta, tb := a.Suit == tr, b.Suit == tr; ta != tb {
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
