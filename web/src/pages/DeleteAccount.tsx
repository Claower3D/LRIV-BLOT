import PageHero from '../components/PageHero'
import { FormEvent, useState } from 'react'
import { SITE } from '../config'

type Status = 'idle' | 'sending' | 'done' | 'error'

// Страница удаления аккаунта — обязательна для публикации в Google Play.
export default function DeleteAccount() {
  const [status, setStatus] = useState<Status>('idle')
  const [error, setError] = useState('')

  async function onSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault()
    const form = new FormData(e.currentTarget)
    setStatus('sending')
    setError('')
    try {
      const res = await fetch('/api/account-deletion', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          playerId: String(form.get('playerId') ?? '').trim(),
          email: String(form.get('email') ?? '').trim(),
          reason: String(form.get('reason') ?? '').trim(),
        }),
      })
      if (!res.ok) {
        const data = await res.json().catch(() => ({}))
        throw new Error(data.error || 'Не удалось отправить заявку')
      }
      setStatus('done')
    } catch (err) {
      setStatus('error')
      setError(err instanceof Error ? err.message : 'Не удалось отправить заявку')
    }
  }

  return (
    <>
      <PageHero title="Удаление аккаунта" lead="Удалить аккаунт можно в игре или заявкой на этой странице." />
      <section className="section-tight">
        <div className="container prose">
<h2>Способ 1 — в игре</h2>
        <ol>
          <li>Откройте {SITE.name} и войдите в аккаунт.</li>
          <li>Перейдите в <b>Настройки → Аккаунт</b>.</li>
          <li>Нажмите <b>«Удалить аккаунт»</b> и подтвердите действие.</li>
        </ol>

        <h2>Способ 2 — заявка на сайте</h2>
        <p>
          Если у вас нет доступа к игре, оставьте заявку. Мы проверим, что аккаунт принадлежит вам,
          и удалим его в течение 30 дней.
        </p>

        {status === 'done' ? (
          <div className="notice notice--ok">
            Заявка принята. Мы напишем на указанную почту, чтобы подтвердить удаление.
          </div>
        ) : (
          <form className="form" onSubmit={onSubmit}>
            <label>
              ID игрока или игровое имя
              <input name="playerId" required maxLength={64} placeholder="Например, 102938 или Aram_77" />
            </label>
            <label>
              Электронная почта для связи
              <input name="email" type="email" required maxLength={254} placeholder="you@example.com" />
            </label>
            <label>
              Причина (необязательно)
              <textarea name="reason" rows={3} maxLength={1000} />
            </label>
            {status === 'error' && <div className="notice notice--err">{error}</div>}
            <button className="btn" type="submit" disabled={status === 'sending'}>
              {status === 'sending' ? 'Отправляем…' : 'Отправить заявку'}
            </button>
          </form>
        )}

        <h2>Что будет удалено</h2>
        <ul>
          <li>профиль, игровое имя и аватар;</li>
          <li>рейтинг, статистика и история партий;</li>
          <li>список друзей и внутриигровые предметы.</li>
        </ul>
        <p className="muted">
          Записи о покупках могут храниться дольше, если этого требует закон (например, налоговый учёт).
          Удаление необратимо — восстановить аккаунт будет нельзя.
        </p>
      </div>
    </section>
    </>
  )
}
