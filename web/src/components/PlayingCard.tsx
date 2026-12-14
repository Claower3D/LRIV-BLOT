import type { CSSProperties, ReactNode } from 'react'

export type Suit = '♠' | '♥' | '♦' | '♣'

const RED = new Set<Suit>(['♥', '♦'])
// Русские обозначения, как на постсоветских столах
const FACE: Record<string, string> = { J: 'В', Q: 'Д', K: 'К', A: 'Т' }
const SUIT_CODE: Record<Suit, string> = { '♠': 'S', '♥': 'H', '♦': 'D', '♣': 'C' }

/** Путь к нарисованной карте колоды LRIV BLOT (те же, что в приложении). */
export function cardArt(rank: string, suit: Suit) {
  return `/cards/${rank === '10' ? 'T' : rank}${SUIT_CODE[suit]}.webp`
}

type Props = {
  rank: string
  suit: Suit
  className?: string
  style?: CSSProperties
  children?: ReactNode
  label?: string
  /** наклон за курсором с бликом */
  tilt?: boolean
  /** ключ, при смене которого карта переворачивается рубашкой и обратно */
  flipKey?: string | number
}

/**
 * Объёмная игральная карта: лицо, рубашка, толщина, наклон за курсором
 * и блик (наклон включается атрибутом data-tilt, см. useTilt в Layout).
 */
export default function PlayingCard({ rank, suit, className = '', style, children, label, tilt = true, flipKey }: Props) {
  if (!children) {
    return (
      <div
        className={`pcard pcard--art ${className}`}
        style={style}
        data-tilt={tilt ? '' : undefined}
        role={label ? 'img' : undefined}
        aria-label={label}
      >
        <div className="pcard__inner" key={flipKey}>
          <div className="pcard__edge" aria-hidden="true" />
          <img className="pcard__back" src="/cards/back.webp" alt="" aria-hidden="true" draggable={false} />
          <img className="pcard__front" src={cardArt(rank, suit)} alt="" aria-hidden="true" draggable={false} />
        </div>
      </div>
    )
  }
  const shown = FACE[rank] ?? rank
  const isFace = rank === 'J' || rank === 'Q' || rank === 'K'
  return (
    <div
      className={`pcard ${RED.has(suit) ? 'pcard--red' : 'pcard--black'} ${children ? 'pcard--content' : ''} ${className}`}
      style={style}
      data-tilt={tilt ? '' : undefined}
      role={label ? 'img' : undefined}
      aria-label={label}
    >
      <div className="pcard__inner" key={flipKey}>
        <div className="pcard__edge" aria-hidden="true" />
        <div className="pcard__back" aria-hidden="true">
          <span className="pcard__medal">LB</span>
        </div>
        <div className="pcard__front">
          <span className="pcard__corner pcard__corner--tl" aria-hidden="true">
            <b>{shown}</b>
            <i>{suit}</i>
          </span>
          <span className="pcard__corner pcard__corner--br" aria-hidden="true">
            <b>{shown}</b>
            <i>{suit}</i>
          </span>
          {children ? (
            <div className="pcard__body">{children}</div>
          ) : isFace ? (
            <span className="pcard__face" aria-hidden="true">
              <b>{shown}</b>
              <i>{suit}</i>
            </span>
          ) : (
            <span className="pcard__pip" aria-hidden="true">{suit}</span>
          )}
          <span className="pcard__glare" aria-hidden="true" />
        </div>
      </div>
    </div>
  )
}
