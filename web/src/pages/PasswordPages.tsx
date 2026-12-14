import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { api, ApiError, type Player } from '../api'
import { useAuth } from '../auth'
import AuthShell from '../components/AuthShell'
import { Field, StrengthMeter } from '../components/Field'

/** /forgot-password — запрос ссылки для сброса */
export function ForgotPassword() {
  const [email, setEmail] = useState('')
  const [sent, setSent] = useState(false)
  const [devLink, setDevLink] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setError('')
    try {
      const r = await api<{ devLink?: string }>('/api/auth/forgot-password', { method: 'POST', body: { email } })
      setDevLink(r.devLink ?? '')
      setSent(true)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Не удалось отправить')
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthShell title="Восстановление пароля" lead="Пришлём на почту ссылку, по которой можно задать новый пароль."
      footer={<>Вспомнили? <Link to="/login">Войти</Link></>}>
      {sent ? (
        <>
          <div className="notice notice--ok">
            Если аккаунт с адресом <b>{email}</b> существует, письмо уже в пути. Ссылка действует 1 час. Не видите письма — проверьте «Спам».
          </div>
          <DevLink link={devLink} />
        </>
      ) : (
        <form className="auth-form" onSubmit={submit} noValidate>
          <Field label="Почта, указанная при регистрации" type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
          {error && <div className="notice notice--err" role="alert">{error}</div>}
          <button className="btn btn--block" type="submit" disabled={busy || !email}>{busy ? 'Отправляем…' : 'Отправить ссылку'}</button>
        </form>
      )}
    </AuthShell>
  )
}

/** /reset-password?token=… — новый пароль */
export function ResetPassword() {
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''
  const [pw, setPw] = useState('')
  const [pw2, setPw2] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const { setPlayer } = useAuth()
  const navigate = useNavigate()

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (pw !== pw2) return setError('Пароли не совпадают')
    setBusy(true)
    setError('')
    try {
      const r = await api<{ player: Player }>('/api/auth/reset-password', { method: 'POST', body: { token, password: pw } })
      setPlayer(r.player)
      navigate('/account', { replace: true, state: { passwordChanged: true } })
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Не удалось сменить пароль')
    } finally {
      setBusy(false)
    }
  }

  if (!token) {
    return (
      <AuthShell title="Ссылка неполная" footer={<Link to="/forgot-password">Запросить новую ссылку</Link>}>
        <div className="notice notice--err">Откройте ссылку из письма целиком или запросите новую.</div>
      </AuthShell>
    )
  }
  return (
    <AuthShell title="Новый пароль" lead="После смены пароля мы выйдем из аккаунта на всех остальных устройствах.">
      <form className="auth-form" onSubmit={submit} noValidate>
        <Field label="Новый пароль" type="password" autoComplete="new-password" value={pw} onChange={(e) => setPw(e.target.value)}
          hint="Минимум 8 символов, буквы и цифры." />
        <StrengthMeter pw={pw} />
        <Field label="Ещё раз" type="password" autoComplete="new-password" value={pw2} onChange={(e) => setPw2(e.target.value)} />
        {error && <div className="notice notice--err" role="alert">{error} {error.includes('Ссылка') && <Link to="/forgot-password">Запросить снова</Link>}</div>}
        <button className="btn btn--block" type="submit" disabled={busy || !pw}>{busy ? 'Сохраняем…' : 'Сохранить и войти'}</button>
      </form>
    </AuthShell>
  )
}

/** /verify-email?token=… — подтверждение почты по ссылке из письма */
export function VerifyEmail() {
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''
  const [state, setState] = useState<'wait' | 'ok' | 'err'>('wait')
  const [error, setError] = useState('')
  const { refresh } = useAuth()
  const once = useRef(false)

  useEffect(() => {
    if (once.current) return // StrictMode вызывает эффект дважды, а ссылка одноразовая
    once.current = true
    api('/api/auth/verify-email', { method: 'POST', body: { token } })
      .then(() => { setState('ok'); refresh() })
      .catch((e) => { setState('err'); setError(e.message) })
  }, [token, refresh])

  return (
    <AuthShell title={state === 'ok' ? 'Почта подтверждена' : state === 'err' ? 'Не получилось' : 'Проверяем ссылку…'}>
      {state === 'ok' && <div className="notice notice--ok">Готово! Теперь вы сможете восстановить пароль, если забудете его.</div>}
      {state === 'err' && <div className="notice notice--err">{error}</div>}
      {state !== 'wait' && <Link className="btn btn--block" to="/account">В профиль</Link>}
    </AuthShell>
  )
}

/** В локальной разработке письма не уходят — показываем ссылку прямо на странице. */
export function DevLink({ link }: { link?: string }) {
  if (!link) return null
  const path = link.replace(/^https?:\/\/[^/]+/, '')
  return (
    <div className="notice notice--test">
      Режим разработки: письмо не отправлено, а записано в окно сервера. <Link to={path}>Открыть ссылку из письма</Link>
    </div>
  )
}
