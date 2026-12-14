import { useEffect, useState, type FormEvent } from 'react'
import { Link, Navigate, useLocation } from 'react-router-dom'
import { api, ApiError, formatChips, type ChipTx, type Player } from '../api'
import { useAuth } from '../auth'
import Chip3D from '../components/Chip3D'
import { Field, StrengthMeter } from '../components/Field'
import { DevLink } from './PasswordPages'

const REASONS: Record<string, string> = {
  signup_bonus: 'Подарок за регистрацию',
  purchase: 'Покупка фишек',
  game_win: 'Выигрыш в партии',
  game_loss: 'Проигрыш в партии',
  stake: 'Ставка за стол',
  win: 'Выигрыш за столом',
  admin: 'Корректировка',
}
const PROVIDERS: Record<string, string> = { google: 'Google', apple: 'Apple', dev: 'тестовый вход', password: 'почта и пароль' }

type NavState = { welcome?: boolean; devLink?: string; passwordChanged?: boolean } | null

export default function Account() {
  const { player, loading, setPlayer, logout } = useAuth()
  const state = useLocation().state as NavState
  const [history, setHistory] = useState<ChipTx[] | null>(null)
  const [editing, setEditing] = useState(false)
  const [nick, setNick] = useState('')
  const [nickError, setNickError] = useState('')
  const [verifyMsg, setVerifyMsg] = useState<{ text: string; devLink?: string } | null>(null)

  useEffect(() => {
    if (!player) return
    api<ChipTx[]>('/api/me/chips/history').then(setHistory).catch(() => setHistory([]))
  }, [player?.chips]) // eslint-disable-line react-hooks/exhaustive-deps

  if (loading) return <section className="page" />
  if (!player) return <Navigate to="/login?next=/account" replace />

  const saveNick = async (e: FormEvent) => {
    e.preventDefault()
    setNickError('')
    try {
      setPlayer(await api<Player>('/api/me', { method: 'PATCH', body: { nickname: nick } }))
      setEditing(false)
    } catch (err) {
      setNickError(err instanceof Error ? err.message : 'Не удалось сохранить')
    }
  }

  const resend = async () => {
    try {
      const r = await api<{ devLink?: string }>('/api/auth/resend-verification', { method: 'POST', body: {} })
      setVerifyMsg({ text: `Письмо отправлено на ${player.email}.`, devLink: r.devLink })
    } catch (e) {
      setVerifyMsg({ text: e instanceof Error ? e.message : 'Не удалось отправить' })
    }
  }

  return (
    <section className="page account">
      <div className="container">
        {state?.welcome && (
          <div className="notice notice--ok">Добро пожаловать за стол! Стартовые фишки уже на вашем счёте.</div>
        )}
        {state?.passwordChanged && <div className="notice notice--ok">Пароль изменён. На других устройствах нужно войти заново.</div>}
        <DevLink link={state?.devLink} />

        {player.hasPassword && !player.emailVerified && (
          <div className="notice notice--warn">
            <span>Подтвердите почту <b>{player.email}</b> — без этого не получится восстановить пароль.</span>
            <button className="link-btn" onClick={resend}>Отправить письмо ещё раз</button>
            {verifyMsg && <span className="notice__sub">{verifyMsg.text}</span>}
            <DevLink link={verifyMsg?.devLink} />
          </div>
        )}

        <div className="account__grid">
          <div className="profile">
            <div className="profile__avatar">
              {player.avatarUrl ? <img src={player.avatarUrl} alt="" referrerPolicy="no-referrer" /> : <span>{player.nickname.slice(0, 1)}</span>}
            </div>
            {editing ? (
              <form className="profile__edit" onSubmit={saveNick}>
                <input value={nick} onChange={(e) => setNick(e.target.value)} maxLength={24} minLength={2} required autoFocus aria-label="Игровое имя" />
                <button className="btn" type="submit">Сохранить</button>
                <button className="btn btn--ghost" type="button" onClick={() => setEditing(false)}>Отмена</button>
              </form>
            ) : (
              <h1 className="profile__name">
                {player.nickname}
                <button className="link-btn" onClick={() => { setNick(player.nickname); setEditing(true) }}>Изменить имя</button>
              </h1>
            )}
            {nickError && <div className="notice notice--err">{nickError}</div>}
            <dl className="profile__facts">
              <div><dt>ID игрока</dt><dd>{player.id}</dd></div>
              <div><dt>Рейтинг</dt><dd>{player.rating}</dd></div>
              {player.email && <div><dt>Почта</dt><dd>{player.email}{player.emailVerified ? ' ✓' : ''}</dd></div>}
              <div><dt>Вход</dt><dd>{player.providers.map((p) => PROVIDERS[p] ?? p).join(', ')}</dd></div>
            </dl>
            <button className="btn btn--ghost" onClick={logout}>Выйти</button>
          </div>

          <div className="balance">
            <div className="balance__stack" aria-hidden="true">
              <Chip3D color="yellow" size={92} stack={Math.min(12, Math.max(1, Math.round(Math.log10(player.chips + 1) * 2)))} tilt={60} />
            </div>
            <div>
              <p className="balance__label">Ваши фишки</p>
              <p className="balance__value">{formatChips(player.chips)}</p>
              <Link className="btn" to="/shop">Купить фишки</Link>
            </div>
          </div>
        </div>

        <div className="account__cols">
          <div>
            <h2 className="account__h2">История фишек</h2>
            {history === null ? (
              <p className="muted">Загружаем…</p>
            ) : history.length === 0 ? (
              <p className="muted">Пока пусто. Сыграйте первую партию или пополните счёт.</p>
            ) : (
              <ul className="ledger">
                {history.map((t) => (
                  <li key={t.id}>
                    <span>{REASONS[t.reason] ?? t.reason}</span>
                    <time className="muted">{new Date(t.createdAt).toLocaleString('ru-RU', { dateStyle: 'medium', timeStyle: 'short' })}</time>
                    <b className={t.delta >= 0 ? 'plus' : 'minus'}>{t.delta >= 0 ? '+' : '−'}{formatChips(Math.abs(t.delta))}</b>
                  </li>
                ))}
              </ul>
            )}
          </div>
          {(player.hasPassword || player.email) && <PasswordCard player={player} />}
        </div>

        <p className="account__danger">
          Хотите удалить аккаунт? <Link to="/delete-account">Как это сделать</Link>
        </p>
      </div>
    </section>
  )
}

function PasswordCard({ player }: { player: Player }) {
  const { setPlayer } = useAuth()
  const [cur, setCur] = useState('')
  const [pw, setPw] = useState('')
  const [err, setErr] = useState<{ field?: string; text: string } | null>(null)
  const [ok, setOk] = useState(false)
  const [busy, setBusy] = useState(false)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setErr(null)
    setOk(false)
    try {
      const r = await api<{ player: Player }>('/api/me/password', { method: 'POST', body: { currentPassword: cur, newPassword: pw } })
      setPlayer(r.player)
      setOk(true)
      setCur('')
      setPw('')
    } catch (e) {
      setErr({ field: e instanceof ApiError ? e.field : undefined, text: e instanceof Error ? e.message : 'Ошибка' })
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="side-card" onSubmit={submit}>
      <h2 className="account__h2">{player.hasPassword ? 'Смена пароля' : 'Задать пароль'}</h2>
      {!player.hasPassword && <p className="muted">Сейчас вы входите через {player.providers.includes('google') ? 'Google' : 'Apple'}. Пароль позволит входить и по почте.</p>}
      {player.hasPassword && (
        <Field label="Текущий пароль" type="password" autoComplete="current-password" value={cur} onChange={(e) => setCur(e.target.value)}
          error={err?.field === 'currentPassword' ? err.text : undefined} />
      )}
      <Field label="Новый пароль" type="password" autoComplete="new-password" value={pw} onChange={(e) => setPw(e.target.value)}
        error={err?.field === 'newPassword' ? err.text : undefined} hint="Минимум 8 символов, буквы и цифры." />
      <StrengthMeter pw={pw} />
      {err && !err.field && <div className="notice notice--err">{err.text}</div>}
      {ok && <div className="notice notice--ok">Пароль сохранён. Другие устройства вышли из аккаунта.</div>}
      <button className="btn" type="submit" disabled={busy || !pw}>{busy ? 'Сохраняем…' : 'Сохранить пароль'}</button>
    </form>
  )
}
