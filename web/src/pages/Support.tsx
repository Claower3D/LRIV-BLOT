import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api, ApiError } from '../api'
import { useAuth } from '../auth'
import { Field } from '../components/Field'
import PageHero from '../components/PageHero'
import { SITE } from '../config'

const TOPICS = [
  { id: 'account', label: 'Аккаунт и вход' },
  { id: 'payment', label: 'Покупка фишек' },
  { id: 'game', label: 'Правила и игра' },
  { id: 'bug', label: 'Ошибка в приложении' },
  { id: 'other', label: 'Другое' },
]

export default function Support() {
  const { player } = useAuth()
  const [f, setF] = useState({ name: player?.nickname ?? '', email: player?.email ?? '', topic: '', message: '' })
  const [err, setErr] = useState<{ field?: string; text: string } | null>(null)
  const [done, setDone] = useState<number | null>(null)
  const [busy, setBusy] = useState(false)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setErr(null)
    try {
      const r = await api<{ id: number }>('/api/support', { method: 'POST', body: f })
      setDone(r.id)
    } catch (e) {
      setErr({ field: e instanceof ApiError ? e.field : undefined, text: e instanceof Error ? e.message : 'Ошибка' })
    } finally {
      setBusy(false)
    }
  }
  const fe = (k: string) => (err?.field === k ? err.text : undefined)

  return (
    <>
      <PageHero title="Поддержка" lead="Опишите вопрос — ответ придёт на почту, которую вы укажете." />
      <section className="section-tight">
        <div className="container support">
          <div className="support__form">
            {done ? (
              <div className="notice notice--ok">
                Обращение №{done} принято. Ответим на <b>{f.email}</b>.
              </div>
            ) : (
              <form onSubmit={submit} noValidate className="auth-form">
                <div className="form-row">
                  <Field label="Как к вам обращаться" value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} error={fe('name')} maxLength={64} />
                  <Field label="Почта для ответа" type="email" value={f.email} onChange={(e) => setF({ ...f, email: e.target.value })} error={fe('email')} />
                </div>
                <fieldset className={`chips-select ${fe('topic') ? 'is-error' : ''}`}>
                  <legend>Тема</legend>
                  {TOPICS.map((t) => (
                    <button type="button" key={t.id} aria-pressed={f.topic === t.id} onClick={() => setF({ ...f, topic: t.id })}>{t.label}</button>
                  ))}
                  {fe('topic') && <p className="field__error">{fe('topic')}</p>}
                </fieldset>
                <div className={`field ${fe('message') ? 'field--error' : ''}`}>
                  <label htmlFor="msg">Сообщение</label>
                  <textarea id="msg" rows={6} maxLength={3000} value={f.message} onChange={(e) => setF({ ...f, message: e.target.value })}
                    placeholder="Опишите, что случилось. Если вопрос про покупку — укажите время и сумму." />
                  {fe('message') && <p className="field__error">{fe('message')}</p>}
                </div>
                {err && !err.field && <div className="notice notice--err">{err.text}</div>}
                <button className="btn" type="submit" disabled={busy}>{busy ? 'Отправляем…' : 'Отправить'}</button>
              </form>
            )}
          </div>
          <aside className="support__aside">
            <div className="side-card">
              <h3>Быстрые ответы</h3>
              <ul className="link-list">
                <li><Link to="/faq">Частые вопросы</Link></li>
                <li><Link to="/forgot-password">Восстановить пароль</Link></li>
                <li><Link to="/rules">Правила игры</Link></li>
                <li><Link to="/delete-account">Удалить аккаунт</Link></li>
              </ul>
            </div>
            <div className="side-card">
              <h3>Почта</h3>
              <p><a href={`mailto:${SITE.supportEmail}`}>{SITE.supportEmail}</a></p>
            </div>
          </aside>
        </div>
      </section>
    </>
  )
}
