// Правила LRIV BLOT в виде данных — их использует страница правил и калькулятор.
// Те же формулы — на игровом сервере (server/internal/blot), сайт и игра считают одинаково.

import type { Suit } from '../components/PlayingCard'

/** Цель партии. */
export const TARGET = 355

export type CardValue = { rank: string; name: string; trump: number; plain: number; boy: number; all: number }

// Порядок — по старшинству в козыре
export const CARD_VALUES: CardValue[] = [
  { rank: 'J', name: 'Валет', trump: 20, plain: 2, boy: 2, all: 20 },
  { rank: '9', name: 'Девятка', trump: 14, plain: 0, boy: 0, all: 15 },
  { rank: 'A', name: 'Туз', trump: 11, plain: 11, boy: 19, all: 11 },
  { rank: '10', name: 'Десятка', trump: 10, plain: 10, boy: 10, all: 10 },
  { rank: 'K', name: 'Король', trump: 4, plain: 4, boy: 4, all: 4 },
  { rank: 'Q', name: 'Дама', trump: 3, plain: 3, boy: 3, all: 3 },
  { rank: '8', name: 'Восьмёрка', trump: 0, plain: 0, boy: 0, all: 0 },
  { rank: '7', name: 'Семёрка', trump: 0, plain: 0, boy: 0, all: 0 },
]

export const ORDER_TRUMP = ['J', '9', 'A', '10', 'K', 'Q', '8', '7']
export const ORDER_PLAIN = ['A', '10', 'K', 'Q', 'J', '9', '8', '7']

export type Combo = { name: string; points: number; cards: { rank: string; suit: Suit }[]; note: string }

export const SEQUENCES: Combo[] = [
  { name: 'Терц', points: 20, note: 'Три карты одной масти подряд', cards: [{ rank: '7', suit: '♥' }, { rank: '8', suit: '♥' }, { rank: '9', suit: '♥' }] },
  { name: '50', points: 50, note: 'Четыре карты одной масти подряд', cards: [{ rank: 'J', suit: '♠' }, { rank: 'Q', suit: '♠' }, { rank: 'K', suit: '♠' }, { rank: 'A', suit: '♠' }] },
  { name: '100', points: 100, note: 'Пять и больше карт одной масти подряд', cards: [{ rank: '10', suit: '♦' }, { rank: 'J', suit: '♦' }, { rank: 'Q', suit: '♦' }, { rank: 'K', suit: '♦' }, { rank: 'A', suit: '♦' }] },
]

/** Четвёрки — четыре одинаковые карты: стоимость с козырем, в бое и во «всех козырях». */
export const FOURS = [
  { rank: 'J', name: 'Четыре валета', trump: 200, boy: 100, all: 200 },
  { rank: '9', name: 'Четыре девятки', trump: 140, boy: 0, all: 150 },
  { rank: 'A', name: 'Четыре туза', trump: 110, boy: 190, all: 110 },
  { rank: '10', name: 'Четыре десятки', trump: 100, boy: 100, all: 100 },
  { rank: 'K', name: 'Четыре короля', trump: 100, boy: 100, all: 100 },
  { rank: 'Q', name: 'Четыре дамы', trump: 100, boy: 100, all: 100 },
]

/** Множители ставки — одинаковые для всех контрактов. */
export const MULTIPLIERS = { none: 1, kontra: 2, rekontra: 4 } as const

export type Game = 'trump' | 'boy' | 'all'
export type ContractKind = 'normal' | 'capot' | 'kananch'

/** Всего очков в раздаче (с последней взяткой) и «база» в саях. */
export const TOTAL_POINTS: Record<Game, number> = { trump: 162, boy: 162, all: 262 }
export const BASE: Record<Game, { normal: number; capot: number; kananch: number }> = {
  trump: { normal: 16, capot: 25, kananch: 35 },
  boy: { normal: 16, capot: 25, kananch: 35 },
  all: { normal: 26, capot: 35, kananch: 45 },
}

export type DealInput = {
  contract: number // заявка: 8, 9, 10…
  game: Game
  kind: ContractKind // обычная заявка, капут или кананч
  double: 'none' | 'kontra' | 'rekontra'
  bidderCardPoints: number // очки пары, взявшей базар, во взятках, с последней взяткой
  bidderCombos: number // её засчитанные бонусы в очках (20, 50, 100…), включая блот-реблот
  defenderCombos: number // то же у соперников
  /** some — обычная раздача; all — пара взяла все 8 взяток; solo — все 8 у одного заказавшего; none — ни одной */
  tricks: 'some' | 'all' | 'solo' | 'none'
}

export type DealResult = {
  made: boolean
  bidderSai: number
  defenderSai: number
  needed: number
  have: number
  multiplier: number
  base: number
  bidderScore: number
  defenderScore: number
  reverseCapot: boolean
  endsMatch: boolean
  explain: string[]
}

const sai = (p: number) => Math.round(p / 10)

/** Подсчёт одной раздачи по правилам LRIV BLOT. Итоговые очки — в «саях». */
export function scoreDeal(d: DealInput): DealResult {
  const total = TOTAL_POINTS[d.game]
  const m = MULTIPLIERS[d.double]
  const allTricks = d.tricks === 'all' || d.tricks === 'solo'
  const reverseCapot = d.tricks === 'none'
  const pts = allTricks ? total : reverseCapot ? 0 : Math.max(0, Math.min(total, d.bidderCardPoints))
  const bidderSai = sai(pts)
  const defenderSai = sai(total - pts)
  const bc = sai(d.bidderCombos)
  const dc = sai(d.defenderCombos)
  const needed = d.contract * 10
  const have = pts + d.bidderCombos
  const stake = d.contract * m
  const b = BASE[d.game]
  const explain: string[] = []

  let made: boolean
  let base: number
  if (d.kind === 'capot') {
    made = allTricks
    base = b.capot
  } else if (d.kind === 'kananch') {
    made = d.tricks === 'solo'
    base = b.kananch
  } else {
    made = allTricks || have >= needed
    base = allTricks ? b.capot : b.normal
  }

  explain.push(`Взятки пары, взявшей базар: ${pts} → ${bidderSai} саев, соперников: ${total - pts} → ${defenderSai} саев.`)
  if (d.kind === 'normal') {
    explain.push(`Нужно ${needed}, набрано ${pts} + ${d.bidderCombos} бонусов = ${have}. Контракт ${made ? 'выполнен' : 'провален'}.`)
  } else {
    explain.push(`${d.kind === 'capot' ? 'Капут' : 'Кананч'}: ${made ? 'все 8 взяток взяты — выполнен' : 'не все взятки — провален'}. База ${base} вместо ${b.normal}.`)
  }

  let bidderScore: number
  let defenderScore: number
  if (!made) {
    bidderScore = 0
    defenderScore = stake + base + bc + dc
    explain.push(`Соперники: заявка ${d.contract} × ${m} = ${stake}, плюс ${base} и все бонусы обеих команд (${bc + dc}). Их саи не учитываются.`)
  } else if (d.double !== 'none') {
    bidderScore = stake + base + bc + dc
    defenderScore = 0
    explain.push(`С ${d.double === 'kontra' ? 'контрой' : 'реконтрой'} выполненный контракт забирает всё: ${stake} + ${base} + бонусы обеих команд (${bc + dc}). Соперники — 0.`)
  } else {
    const opp = allTricks ? 0 : defenderSai
    bidderScore = Math.max(0, stake + base - opp + bc)
    defenderScore = opp + dc
    explain.push(`Взявшие базар: ${stake} + ${base} − ${opp} (саи соперников) + свои бонусы ${bc} = ${bidderScore}. Соперники: свои ${opp} саев + бонусы ${dc}.`)
  }
  const endsMatch = made && d.kind === 'capot' && d.double !== 'none'
  if (endsMatch) explain.push('Капут, заявленный с контрой и выполненный, сразу выигрывает матч.')
  if (reverseCapot) explain.push('Обратный капут: пара, взявшая базар, не взяла ни одной взятки и сразу проигрывает матч.')
  return { made, bidderSai, defenderSai, needed, have, multiplier: m, base, bidderScore, defenderScore, reverseCapot, endsMatch, explain }
}
