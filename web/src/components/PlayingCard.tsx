import type { CSSProperties, ReactNode } from 'react'

export type Suit = '♠' | '♥' | '♦' | '♣'

const RED = new Set<Suit>(['♥', '♦'])
// Русские обозначения, как в армянском блоте на постсоветских столах
const FACE: Record<string, string> = { J: 'В', Q: 'Д', K: 'К', A: 'Т' }

type Props = {
  rank: string
  suit: Suit
  className?: string
  style?: CSSProperties
  children?: ReactNode
  label?: string
}

/** Игральная карта на CSS: слоновая кость, золотой кант, индексы по углам. */
export default function PlayingCard({ rank, suit, className = '', style, children, label }: Props) {
  const shown = FACE[rank] ?? rank
  const isFace = rank === 'J' || rank === 'Q' || rank === 'K'
  return (
    <div
      className={`pcard ${RED.has(suit) ? 'pcard--red' : 'pcard--black'} ${className}`}
      style={style}
      role={label ? 'img' : undefined}
      aria-label={label}
      aria-hidden={label ? undefined : children ? undefined : true}
    >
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
    </div>
  )
}
