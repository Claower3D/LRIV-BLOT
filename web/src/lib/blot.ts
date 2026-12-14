// Правила Базар Блота в виде данных — их использует страница правил и калькулятор.
// Те же формулы будут на игровом сервере, чтобы сайт и игра считали одинаково.

import type { Suit } from '../components/PlayingCard'

export type CardValue = { rank: string; name: string; trump: number; plain: number; boy: number }

// Порядок — по старшинству в козыре
export const CARD_VALUES: CardValue[] = [
  { rank: 'J', name: 'Валет', trump: 20, plain: 2, boy: 2 },
  { rank: '9', name: 'Девятка', trump: 14, plain: 0, boy: 0 },
  { rank: 'A', name: 'Туз', trump: 11, plain: 11, boy: 19 },
  { rank: '10', name: 'Десятка', trump: 10, plain: 10, boy: 10 },
  { rank: 'K', name: 'Король', trump: 4, plain: 4, boy: 4 },
  { rank: 'Q', name: 'Дама', trump: 3, plain: 3, boy: 3 },
  { rank: '8', name: 'Восьмёрка', trump: 0, plain: 0, boy: 0 },
  { rank: '7', name: 'Семёрка', trump: 0, plain: 0, boy: 0 },
]

export const ORDER_TRUMP = ['J', '9', 'A', '10', 'K', 'Q', '8', '7']
export const ORDER_PLAIN = ['A', '10', 'K', 'Q', 'J', '9', '8', '7']

export type Combo = { name: string; points: number; cards: { rank: string; suit: Suit }[]; note: string }

export const SEQUENCES: Combo[] = [
  { name: 'Терц', points: 20, note: 'Три карты одной масти подряд', cards: [{ rank: '7', suit: '♥' }, { rank: '8', suit: '♥' }, { rank: '9', suit: '♥' }] },
  { name: 'Полтинник', points: 50, note: 'Четыре карты подряд', cards: [{ rank: 'J', suit: '♠' }, { rank: 'Q', suit: '♠' }, { rank: 'K', suit: '♠' }, { rank: 'A', suit: '♠' }] },
  { name: 'Сотня', points: 100, note: 'Пять и больше карт подряд', cards: [{ rank: '10', suit: '♦' }, { rank: 'J', suit: '♦' }, { rank: 'Q', suit: '♦' }, { rank: 'K', suit: '♦' }, { rank: 'A', suit: '♦' }] },
]

// Каре (четыре одинаковые карты)
export const FOURS_TRUMP_GAME = [
  { rank: 'J', name: 'Четыре валета', points: 200 },
  { rank: '9', name: 'Четыре девятки', points: 140 },
  { rank: 'A', name: 'Четыре туза', points: 110 },
  { rank: '10', name: 'Четыре десятки', points: 100 },
  { rank: 'K', name: 'Четыре короля', points: 100 },
  { rank: 'Q', name: 'Четыре дамы', points: 100 },
]
export const FOURS_BOY_GAME = [
  { rank: 'A', name: 'Четыре туза', points: 190 },
  { rank: '10', name: 'Четыре десятки', points: 100 },
  { rank: 'K', name: 'Четыре короля', points: 100 },
  { rank: 'Q', name: 'Четыре дамы', points: 100 },
  { rank: 'J', name: 'Четыре валета', points: 100 },
]

// Множители ставки
export const MULTIPLIERS = {
  trump: { none: 1, kontra: 2, rekontra: 4 },
  boy: { none: 2, kontra: 3, rekontra: 5 },
} as const

export type DealInput = {
  contract: number // заявка: 8, 9, 10…
  game: 'trump' | 'boy'
  double: 'none' | 'kontra' | 'rekontra'
  bidderCardPoints: number // очки заказавшей пары во взятках, вместе с последней взяткой (0…162)
  bidderCombos: number // засчитанные комбинации заказавшей пары, в малых очках (20, 50, 100…), включая белу
  defenderCombos: number // то же у соперников
  kaput: boolean // заказавшая пара взяла все 8 взяток
}

export type DealResult = {
  made: boolean
  bidderSai: number
  defenderSai: number
  needed: number // сколько малых очков нужно было набрать
  have: number // сколько набрали с комбинациями
  multiplier: number
  bidderScore: number
  defenderScore: number
  explain: string[]
}

/** Подсчёт одной раздачи по правилам стола LRIV BLOT. Все итоговые очки — «большие» (сай). */
export function scoreDeal(d: DealInput): DealResult {
  const m = MULTIPLIERS[d.game][d.double]
  const pts = Math.max(0, Math.min(162, d.bidderCardPoints))
  const bidderSai = d.kaput ? 16 : Math.round(pts / 10)
  const defenderSai = 16 - bidderSai
  const bc = Math.round(d.bidderCombos / 10)
  const dc = Math.round(d.defenderCombos / 10)
  const needed = d.contract * 10
  const have = pts + d.bidderCombos
  const made = d.kaput || have >= needed
  const base = d.kaput ? 25 : 16
  const stake = d.contract * m
  const explain: string[] = []

  explain.push(`Взятки заказавшей пары: ${pts} → ${bidderSai} сай, соперников: ${162 - pts} → ${defenderSai} сай.`)
  explain.push(`Нужно ${needed}, набрано ${pts} + ${d.bidderCombos} за комбинации = ${have}. Контракт ${made ? 'выполнен' : 'не выполнен — «внутри»'}.`)

  let bidderScore: number
  let defenderScore: number
  if (!made) {
    bidderScore = 0
    defenderScore = stake + 16 + bc + dc
    explain.push(`Соперники записывают ставку ${d.contract}×${m} = ${stake}, плюс 16 за раздачу и все комбинации (${bc + dc}).`)
  } else if (d.double !== 'none') {
    bidderScore = stake + base + bc + dc
    defenderScore = 0
    explain.push(`С ${d.double === 'kontra' ? 'контрой' : 'реконтрой'} выполненный контракт забирает всё: ${stake} + ${base} + комбинации обеих пар (${bc + dc}).`)
  } else {
    bidderScore = stake + (d.kaput ? base : bidderSai) + bc
    defenderScore = d.kaput ? 0 : defenderSai + dc
    explain.push(
      d.kaput
        ? `Капот: ставка ${stake} + 25 вместо 16 + свои комбинации (${bc}). Соперники ничего не пишут.`
        : `Заказавшие пишут ставку ${stake} + свои ${bidderSai} сай + комбинации ${bc}; соперники — свои ${defenderSai} сай + комбинации ${dc}.`,
    )
  }
  return { made, bidderSai, defenderSai, needed, have, multiplier: m, bidderScore, defenderScore, explain }
}
