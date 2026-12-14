import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router-dom'
import { api, ApiError, formatChips } from '../api'
import { useAuth } from '../auth'
import AuthShell from '../components/AuthShell'
import { Field, StrengthMeter } from '../components/Field'
import SocialLogin, { type LoginResult } from '../components/SocialLogin'

type Errors = Partial<Record<'nickname' | 'email' | 'password' | 'password2' | 'acceptTerms' | 'form', string>>

export default function Register() {
  const { config, player, setPlayer, loading } = useAuth()
  const [f, setF] = useState({ nickname: '', email: '', password: '', password2: '', acceptTerms: false })
  const [errors, setErrors] = useState<Errors>({})
  const [busy, setBusy] = useState(false)
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const next = params.get('next') || '/account'

  if (!loading && player) return <Navigate to={next} replace />

  const set = (k: keyof typeof f) => (e: React.ChangeEvent<HTMLInputElement>) => {
    const v = e.target.type === 'checkbox' ? e.target.checked : e.target.value
    setF((s) => ({ ...s, [k]: v }))
    if (errors[k as keyof Errors]) setErrors((s) => ({ ...s, [k]: undefined }))
  }

  const done = (r: LoginResult) => {
    setPlayer(r.player)
    navigate(next, { replace: true, state: { welcome: r.created, devLink: r.devLink } })
  }

  const social = async (path: string, body: unknown) => {
    setBusy(true)
    try {
      done(await api<LoginResult>(path, { method: 'POST', body }))
    } catch (e) {
      setErrors({ form: e instanceof ApiError ? e.message : 'Не удалось войти' })
    } finally {
      setBusy(false)
    }
  }

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    // быстрые проверки в браузере; окончательно всё проверяет сервер
    const errs: Errors = {}
    if (f.nickname.trim().length < 2) errs.nickname = 'Имя в игре — от 2 до 24 символов'
    if (!/^\S+@\S+\.\S+$/.test(f.email.trim())) errs.email = 'Проверьте адрес почты'
    if (f.password.length < 8) errs.password = 'Пароль — минимум 8 символов'
    if (f.password !== f.password2) errs.password2 = 'Пароли не совпадают'
    if (!f.acceptTerms) errs.acceptTerms = 'Нужно принять условия'
    setErrors(errs)
    if (Object.keys(errs).length) return

    setBusy(true)
    try {
      done(await api<LoginResult>('/api/auth/register', {
        method: 'POST',
        body: { nickname: f.nickname, email: f.email, password: f.password, acceptTerms: f.acceptTerms },
      }))
    } catch (err) {
      if (err instanceof ApiError && err.field) setErrors({ [err.field]: err.message })
      else setErrors({ form: err instanceof Error ? err.message : 'Не удалось создать аккаунт' })
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthShell
      title="Регистрация"
      lead={<>Создайте аккаунт за минуту{config?.signupBonus ? <> и получите <b>{formatChips(config.signupBonus)} фишек</b> в подарок</> : null}.</>}
      footer={<>Уже есть аккаунт? <Link to="/login">Войдите</Link></>}
    >
      <SocialLogin onToken={social} onError={(m) => setErrors({ form: m })} busy={busy} />

      <form className="auth-form" onSubmit={submit} noValidate>
        <Field label="Имя в игре" autoComplete="nickname" maxLength={24} value={f.nickname} onChange={set('nickname')}
          error={errors.nickname} hint="Его увидят соперники за столом. Можно поменять позже." />
        <Field label="Почта" type="email" autoComplete="email" value={f.email} onChange={set('email')} error={errors.email}
          hint="Пришлём ссылку для подтверждения." />
        <Field label="Пароль" type="password" autoComplete="new-password" value={f.password} onChange={set('password')} error={errors.password}
          hint="Минимум 8 символов, буквы и цифры." />
        <StrengthMeter pw={f.password} />
        <Field label="Пароль ещё раз" type="password" autoComplete="new-password" value={f.password2} onChange={set('password2')} error={errors.password2} />
        <label className={`check ${errors.acceptTerms ? 'check--error' : ''}`}>
          <input type="checkbox" checked={f.acceptTerms} onChange={set('acceptTerms')} />
          <span>
            Мне есть 18 лет, я принимаю <Link to="/terms" target="_blank">условия использования</Link> и{' '}
            <Link to="/privacy" target="_blank">политику конфиденциальности</Link>
          </span>
        </label>
        {errors.acceptTerms && <p className="field__error">{errors.acceptTerms}</p>}
        {errors.form && <div className="notice notice--err" role="alert">{errors.form}</div>}
        <button className="btn btn--block" type="submit" disabled={busy}>{busy ? 'Создаём аккаунт…' : 'Создать аккаунт'}</button>
      </form>
    </AuthShell>
  )
}
