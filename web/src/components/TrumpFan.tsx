import { useState } from 'react'
import Chip3D from './Chip3D'
import PlayingCard from './PlayingCard'

type Mode = 'trump' | 'plain'

// Старшинство и очки карт в блоте
const ORDER: Record<Mode, { rank: string; pts: number }[]> = {
  trump: [
    { rank: 'J', pts: 20 }, { rank: '9', pts: 14 }, { rank: 'A', pts: 11 }, { rank: '10', pts: 10 },
    { rank: 'K', pts: 4 }, { rank: 'Q', pts: 3 }, { rank: '8', pts: 0 }, { rank: '7', pts: 0 },
  ],
  plain: [
    { rank: 'A', pts: 11 }, { rank: '10', pts: 10 }, { rank: 'K', pts: 4 }, { rank: 'Q', pts: 3 },
    { rank: 'J', pts: 2 }, { rank: '9', pts: 0 }, { rank: '8', pts: 0 }, { rank: '7', pts: 0 },
  ],
}
const ALL_RANKS = ['J', '9', 'A', '10', 'K', 'Q', '8', '7']

const NOTE: Record<Mode, string> = {
  trump: 'В козырной масти валет и девятка становятся старшими: валет даёт 20 очков, девятка — 14.',
  plain: 'Без козыря порядок обычный: туз сильнее всех, а валет и девятка почти ничего не стоят.',
}

export default function TrumpFan() {
  const [mode, setMode] = useState<Mode>('trump')
  const order = ORDER[mode]

  return (
    <div className="trump">
      <div className="toggle" role="radiogroup" aria-label="Масть">
        <button role="radio" aria-checked={mode === 'trump'} className={mode === 'trump' ? 'on' : ''} onClick={() => setMode('trump')}>
          Козырная масть
        </button>
        <button role="radio" aria-checked={mode === 'plain'} className={mode === 'plain' ? 'on' : ''} onClick={() => setMode('plain')}>
          Обычная масть
        </button>
        <span className={`toggle__thumb ${mode === 'plain' ? 'toggle__thumb--right' : ''}`} aria-hidden="true" />
      </div>

      <div className="fan" aria-live="polite">
        {ALL_RANKS.map((rank) => {
          const i = order.findIndex((c) => c.rank === rank)
          const { pts } = order[i]
          const off = i - 3.5
          return (
            <div
              key={rank}
              className="fan__slot"
              style={{
                transform: `translateX(calc(${off} * var(--fan-step))) translateY(${off * off * 3}px) rotate(${off * 6}deg)`,
                zIndex: 10 + i,
              }}
            >
              <PlayingCard flipKey={mode} rank={rank} suit="♥" style={{ ['--d' as string]: `${i * 45}ms` }} label={`${rank === 'J' ? 'Валет' : rank === 'Q' ? 'Дама' : rank === 'K' ? 'Король' : rank === 'A' ? 'Туз' : rank}, ${pts} очков, место ${i + 1}`} />
              <Chip3D className="fan__pts" color={pts === 0 ? 'black' : 'yellow'} size={46} tilt={22} label={pts} />
            </div>
          )
        })}
      </div>

      <p className="trump__note">{NOTE[mode]}</p>
      <p className="trump__sum">Всего в раздаче 162 очка, включая 10 за последнюю взятку.</p>
    </div>
  )
}
