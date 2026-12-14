import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, formatChips, formatPrice, type ChipPackage } from '../api'
import { useAuth } from '../auth'
import Chip3D, { type ChipColor } from '../components/Chip3D'

// Чем крупнее пакет, тем выше и пёстрее стопки
const STACKS: { color: ChipColor; n: number }[][] = [
  [{ color: 'red', n: 3 }],
  [{ color: 'red', n: 4 }, { color: 'black', n: 3 }],
  [{ color: 'green', n: 4 }, { color: 'yellow', n: 6 }, { color: 'red', n: 3 }],
  [{ color: 'black', n: 6 }, { color: 'yellow', n: 8 }, { color: 'green', n: 5 }],
  [{ color: 'red', n: 7 }, { color: 'yellow', n: 10 }, { color: 'black', n: 8 }, { color: 'green', n: 5 }],
]

type CheckoutResult = { status: string; chips: number; balance: number }

export default function Shop() {
  const { player, setPlayer, config } = useAuth()
  const [packages, setPackages] = useState<ChipPackage[]>([])
  const [mode, setMode] = useState('')
  const [buying, setBuying] = useState('')
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null)

  useEffect(() => {
    api<{ packages: ChipPackage[]; mode: string }>('/api/shop/packages')
      .then((r) => { setPackages(r.packages); setMode(r.mode) })
      .catch((e) => setMessage({ ok: false, text: e.message }))
  }, [])

  const buy = async (p: ChipPackage) => {
    setBuying(p.id)
    setMessage(null)
    try {
      const r = await api<CheckoutResult>('/api/shop/checkout', { method: 'POST', body: { packageId: p.id } })
      if (player) setPlayer({ ...player, chips: r.balance })
      setMessage({ ok: true, text: `Начислено ${formatChips(r.chips)} фишек. Баланс: ${formatChips(r.balance)}.` })
    } catch (e) {
      setMessage({ ok: false, text: e instanceof Error ? e.message : 'Не удалось купить' })
    } finally {
      setBuying('')
    }
  }

  return (
    <section className="page shop">
      <div className="container">
        <header className="sec-head">
          <h1 className="shop__title">Фишки</h1>
          <p>
            {player ? <>На счету: <b className="gold">{formatChips(player.chips)}</b> фишек.</> : 'Войдите, чтобы покупать фишки и видеть баланс.'}
          </p>
        </header>

        {(mode || config?.paymentsMode) === 'test' && (
          <div className="notice notice--test">Тестовый режим: оплата не списывается, фишки начисляются сразу.</div>
        )}
        {message && <div className={`notice ${message.ok ? 'notice--ok' : 'notice--err'}`} role="status">{message.text}</div>}

        <div className="packs">
          {packages.map((p, i) => (
            <article key={p.id} className={`pack ${p.badge ? 'pack--hot' : ''}`}>
              {p.badge && <span className="pack__badge">{p.badge}</span>}
              <div className="pack__stacks" aria-hidden="true">
                {(STACKS[i] ?? STACKS[STACKS.length - 1]).map((s, k) => (
                  <Chip3D key={k} color={s.color} size={50} stack={s.n} tilt={60} />
                ))}
              </div>
              <h2 className="pack__chips">{formatChips(p.chips)}</h2>
              <p className="pack__name">
                {p.title}
                {p.bonusPct > 0 && <span className="pack__bonus">+{p.bonusPct}% выгоднее</span>}
              </p>
              <p className="pack__price">{formatPrice(p.amountCents, p.currency)}</p>
              {player ? (
                <button className="btn pack__buy" onClick={() => buy(p)} disabled={!!buying}>
                  {buying === p.id ? 'Покупаем…' : 'Купить'}
                </button>
              ) : (
                <Link className="btn btn--ghost pack__buy" to="/login?next=/shop">
                  Войти и купить
                </Link>
              )}
            </article>
          ))}
        </div>

        <p className="muted shop__legal">
          Фишки — игровая валюта LRIV BLOT. Их нельзя вывести, продать или обменять на деньги.
          В приложении на телефоне покупки проходят через App Store и Google Play.
        </p>
      </div>
    </section>
  )
}
