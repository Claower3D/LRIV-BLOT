import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, formatChips } from '../api'
import { useAuth } from '../auth'
import Chip3D from '../components/Chip3D'
import PageHero from '../components/PageHero'

type Row = { rank: number; id: number; nickname: string; avatarUrl: string; rating: number; chips: number }

export default function Leaderboard() {
  const { player } = useAuth()
  const [by, setBy] = useState<'rating' | 'chips'>('rating')
  const [rows, setRows] = useState<Row[] | null>(null)
  const [error, setError] = useState('')

  useEffect(() => {
    setRows(null)
    api<{ players: Row[] }>(`/api/leaderboard?by=${by}`)
      .then((r) => setRows(r.players))
      .catch((e) => { setError(e.message); setRows([]) })
  }, [by])

  const podium = rows?.slice(0, 3) ?? []
  const rest = rows?.slice(3) ?? []
  const medal: ('yellow' | 'black' | 'red')[] = ['yellow', 'black', 'red']

  return (
    <>
      <PageHero title="Рейтинг игроков" lead="Лучшие игроки LRIV BLOT. Рейтинг растёт за победы в партиях и турнирах и падает за поражения." />
      <section className="section-tight">
        <div className="container">
          <div className="toggle toggle--left" role="radiogroup" aria-label="Сортировка">
            <button role="radio" aria-checked={by === 'rating'} className={by === 'rating' ? 'on' : ''} onClick={() => setBy('rating')}>По рейтингу</button>
            <button role="radio" aria-checked={by === 'chips'} className={by === 'chips' ? 'on' : ''} onClick={() => setBy('chips')}>По фишкам</button>
            <span className={`toggle__thumb ${by === 'chips' ? 'toggle__thumb--right' : ''}`} aria-hidden="true" />
          </div>

          {error && <div className="notice notice--err">{error}</div>}
          {rows === null ? (
            <p className="muted">Загружаем рейтинг…</p>
          ) : rows.length === 0 ? (
            <div className="empty">
              <p>Таблица пока пуста — первые места свободны.</p>
              <Link className="btn" to="/register">Занять место</Link>
            </div>
          ) : (
            <>
              <ol className="podium">
                {podium.map((r, i) => (
                  <li key={r.id} className={`podium__place podium__place--${i + 1} ${player?.id === r.id ? 'is-me' : ''}`}>
                    <Chip3D color={medal[i]} size={64} stack={6 - i * 2} tilt={55} label={i + 1} />
                    <span className="podium__name">{r.nickname}</span>
                    <b>{by === 'rating' ? r.rating : formatChips(r.chips)}</b>
                    <small>{by === 'rating' ? 'рейтинг' : 'фишек'}</small>
                  </li>
                ))}
              </ol>
              {rest.length > 0 && (
                <div className="table-wrap">
                  <table className="data-table leaders">
                    <thead><tr><th>Место</th><th>Игрок</th><th>Рейтинг</th><th>Фишки</th></tr></thead>
                    <tbody>
                      {rest.map((r) => (
                        <tr key={r.id} className={player?.id === r.id ? 'is-me' : ''}>
                          <td>{r.rank}</td><td>{r.nickname}</td><td>{r.rating}</td><td>{formatChips(r.chips)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </>
          )}
          <p className="muted note">Каждый новый игрок начинает с рейтингом 1000. Тестовые аккаунты в рейтинг не попадают.</p>
        </div>
      </section>
    </>
  )
}
