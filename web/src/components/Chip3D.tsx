import type { CSSProperties, ReactNode } from 'react'

export type ChipColor = 'red' | 'black' | 'green' | 'yellow' | 'blue'

type Props = {
  color?: ChipColor
  /** диаметр в px */
  size?: number
  /** сколько фишек в стопке */
  stack?: number
  /** наклон к зрителю, градусы: 0 — смотрим в лоб, 60 — почти сверху */
  tilt?: number
  /** текст на верхней фишке */
  label?: ReactNode
  /** крутить фишку при наведении */
  spin?: boolean
  className?: string
  style?: CSSProperties
}

const SLICES = 6 // слоёв на ребро одной фишки — из них складывается объёмный бортик

/**
 * Объёмная казино-фишка на CSS 3D: настоящая толщина, полосатый бортик,
 * можно сложить в стопку. Без картинок и WebGL.
 */
export default function Chip3D({ color = 'red', size = 56, stack = 1, tilt = 24, label, spin, className = '', style }: Props) {
  return (
    <span
      className={`chip3d chip3d--${color} ${spin ? 'chip3d--spin' : ''} ${className}`}
      style={{ ['--s' as string]: `${size}px`, ['--tilt' as string]: `${tilt}deg`, ...style }}
      aria-hidden={label !== undefined ? undefined : true}
    >
      <span className="chip3d__body">
        {Array.from({ length: stack }, (_, z) => (
          <span key={z} className="chip3d__coin" style={{ ['--z' as string]: z }}>
            {Array.from({ length: SLICES }, (_, k) => (
              <span key={k} className="chip3d__slice" style={{ ['--k' as string]: k }} />
            ))}
            <span className="chip3d__top">{z === stack - 1 && label !== undefined ? <b>{label}</b> : null}</span>
          </span>
        ))}
      </span>
    </span>
  )
}
