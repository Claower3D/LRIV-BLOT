# Игровой протокол LRIV BLOT (WebSocket)

Подключение: `wss://<сервер>/ws/game?token=<токен входа>`
(без `token` — игра гостем). Токен приложение получает из `POST /api/auth/login`,
`/api/auth/register`, `/api/auth/google`, `/api/auth/apple` (поле `token`).

Сервер — единственный судья: он раздаёт карты, проверяет каждый ход и считает очки.
Приложение показывает состояние и отправляет действия игрока. Все сообщения — JSON.

## Приложение → сервер

| Сообщение | Когда |
|---|---|
| `{"t":"start","target":151}` | начать партию (101, 151, 201, 301) |
| `{"t":"bid","value":9,"trump":"H"}` | заявка; `trump`: `S` `H` `D` `C` или `NT` (бой); `value` 8…24, `25` — капот |
| `{"t":"pass"}` | пас (и отказ от реконтры) |
| `{"t":"contra"}` | контра — можно вне очереди, если `legal.canContra` |
| `{"t":"recontra"}` | реконтра — если `legal.canRecontra` |
| `{"t":"play","card":"JC"}` | ход картой из `legal.cards` |
| `{"t":"next"}` | после итога раздачи — сразу к следующей (иначе через 8 с) |
| `{"t":"ping"}` | раз в 20–30 с, чтобы соединение не закрылось |

Код карты: достоинство `7 8 9 T J Q K A` + масть `S H D C`. `TH` — десятка червей.

## Сервер → приложение

`{"t":"error","message":"…"}` — действие отклонено (состояние не изменилось).

`{"t":"state", …}` — полное состояние стола глазами игрока после каждого события:

```jsonc
{
  "t": "state",
  "event": {"kind": "play", "seat": 1, "card": "AH"},  // что произошло — для анимации
  "phase": "bidding",          // lobby | bidding | play | done | match_end
  "you": 0, "dealer": 3, "turn": 0,
  "players": [{"name": "Арам", "bot": false, "cards": 8, "team": 0}, …],  // места 0..3 по часовой
  "hand": ["9S", "KH", …],     // только своя рука
  "bids": [{"seat": 1, "action": "bid", "value": 8, "trump": "H"}, …],
  "contract": {"seat": 1, "value": 8, "trump": "H", "double": 0, "capot": false},
  "trick": [{"seat": 1, "card": "AH"}],          // текущая взятка
  "lastTrick": [...], "lastWinner": 2,
  "tricksWon": [3, 2],
  "combos": [{"seat": 2, "kind": "terz", "points": 20, "cards": ["7H","8H","9H"]}],
  "comboTeam": 0, "belaSeat": -1,
  "result": {"made": true, "score": [22, 6], "cardPoints": [98, 64], "comboPoints": [20, 0], "capot": false, "bidderTeam": 0},
  "scores": [44, 31], "target": 151, "winner": -1,
  "legal": {"cards": [], "minBid": 9, "maxBid": 24, "capotBid": 25,
            "canPass": true, "canContra": false, "canRecontra": false}
}
```

Виды `event.kind`: `deal` (новая раздача), `bid`, `pass`, `contra`, `recontra`,
`play`, `trick` (взятка забрана — `seat` взял), `deal_end`, `redeal` (все спасовали),
`match_end` (`team` — победители).

Пары: места 0 и 2 — команда 0, места 1 и 3 — команда 1. Игрок всегда место 0, партнёр — 2.
