import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router-dom'
import { api, ApiError } from '../api'
import { useAuth } from '../auth'
import AuthShell from '../components/AuthShell'
import { Field } from '../components/Field'
import SocialLogin, { type LoginResult } from '../components/SocialLogin'

export default function Login() {
  const { config, player, setPlayer, loading, serverDown } = useAuth()
  const [email, setEmail] = useState('')
  const [pw, setPw] = useState('')
  const [devName, setDevName] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const next = params.get('next') || '/account'

  const login = async (path: string, body: unknown) => {
    setBusy(true)
    setError('')
    try {
      const r = await api<LoginResult>(path, { method: 'POST', body })
      setPlayer(r.player)
      navigate(next, { replace: true, state: r.created ? { welcome: true } : undefined })
    } catch (e) {
      setError(e instanceof ApiError ? e.message : 'Не удалось войти')
    } finally {
      setBusy(false)
    }
  }

  if (!loading && player) return <Navigate to={next} replace />

  const submit = (e: FormEvent) => {
    e.preventDefault()
    login('/api/auth/login', { email, password: pw })
  }

  return (
    <AuthShell
      title="Вход"
      lead="Один аккаунт для сайта и приложения: фишки, рейтинг и друзья сохраняются."
      footer={<>Нет аккаунта? <Link to={`/register${next !== '/account' ? `?next=${encodeURIComponent(next)}` : ''}`}>Зарегистрируйтесь</Link></>}
    >
      {serverDown && <div className="notice notice--err">Сервер игры не запущен — вход недоступен.</div>}
      <SocialLogin onToken={login} onError={setError} busy={busy} />

      <form className="auth-form" onSubmit={submit} noValidate>
        <Field label="Почта" type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
        <Field label="Пароль" type="password" autoComplete="current-password" value={pw} onChange={(e) => setPw(e.target.value)} required
          hint={<Link to="/forgot-password">Забыли пароль?</Link>} />
        {error && <div className="notice notice--err" role="alert">{error}</div>}
        <button className="btn btn--block" type="submit" disabled={busy || !email || !pw}>{busy ? 'Входим…' : 'Войти'}</button>
      </form>

      {config?.devLogin && (
        <form className="dev-login" onSubmit={(e) => { e.preventDefault(); login('/api/auth/dev', { name: devName }) }}>
          <p className="muted">Быстрый тестовый вход по имени — работает только при локальной разработке.</p>
          <div className="dev-login__row">
            <input value={devName} onChange={(e) => setDevName(e.target.value)} placeholder="Имя игрока" maxLength={32} required aria-label="Имя тестового игрока" />
            <button className="btn btn--ghost" type="submit" disabled={busy}>Войти</button>
          </div>
        </form>
      )}
    </AuthShell>
  )
}
