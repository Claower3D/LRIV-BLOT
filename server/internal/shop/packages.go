// Package shop — пакеты фишек. Цены и количество задаются только на сервере:
// клиент присылает лишь ID пакета, поэтому подменить цену нельзя.
package shop

import "math"

type Package struct {
	ID          string `json:"id"`
	Title       string `json:"title"`
	Chips       int64  `json:"chips"`
	BonusPct    int    `json:"bonusPct"`    // на сколько процентов выгоднее самого маленького пакета (считается сам)
	AmountCents int    `json:"amountCents"` // цена в минимальных единицах: для тенге — тиыны (1 ₸ = 100)
	Currency    string `json:"currency"`
	Badge       string `json:"badge,omitempty"`
}

// TODO: согласовать цены с заказчиком. Пока — в тенге.
var Packages = withBonus([]Package{
	{ID: "chips_10k", Title: "Горсть фишек", Chips: 10_000, AmountCents: 490_00, Currency: "KZT"},
	{ID: "chips_55k", Title: "Стопка", Chips: 55_000, AmountCents: 2_490_00, Currency: "KZT"},
	{ID: "chips_120k", Title: "Столбик", Chips: 120_000, AmountCents: 4_990_00, Currency: "KZT", Badge: "Популярный"},
	{ID: "chips_325k", Title: "Сундук", Chips: 325_000, AmountCents: 11_990_00, Currency: "KZT"},
	{ID: "chips_750k", Title: "Казна", Chips: 750_000, AmountCents: 24_990_00, Currency: "KZT", Badge: "Выгоднее всего"},
})

// withBonus считает выгоду каждого пакета относительно первого (базового).
func withBonus(ps []Package) []Package {
	base := float64(ps[0].Chips) / float64(ps[0].AmountCents)
	for i := range ps[1:] {
		p := &ps[i+1]
		rate := float64(p.Chips) / float64(p.AmountCents)
		p.BonusPct = int(math.Round((rate/base - 1) * 100))
	}
	return ps
}

func Find(id string) (Package, bool) {
	for _, p := range Packages {
		if p.ID == id {
			return p, true
		}
	}
	return Package{}, false
}
