import { useId, useState, type InputHTMLAttributes, type ReactNode } from 'react'

type Props = InputHTMLAttributes<HTMLInputElement> & { label: string; error?: string; hint?: ReactNode }

/** Поле формы: подпись, подсказка и ошибка связаны с полем для экранных дикторов. */
export function Field({ label, error, hint, type = 'text', ...rest }: Props) {
  const id = useId()
  const [show, setShow] = useState(false)
  const isPassword = type === 'password'
  return (
    <div className={`field ${error ? 'field--error' : ''}`}>
      <label htmlFor={id}>{label}</label>
      <div className="field__control">
        <input
          id={id}
          type={isPassword && show ? 'text' : type}
          aria-invalid={!!error}
          aria-describedby={error ? `${id}-err` : hint ? `${id}-hint` : undefined}
          {...rest}
        />
        {isPassword && (
          <button type="button" className="field__eye" onClick={() => setShow((v) => !v)} aria-label={show ? 'Скрыть пароль' : 'Показать пароль'}>
            {show ? 'Скрыть' : 'Показать'}
          </button>
        )}
      </div>
      {error ? <p className="field__error" id={`${id}-err`}>{error}</p> : hint ? <p className="field__hint" id={`${id}-hint`}>{hint}</p> : null}
    </div>
  )
}

/** Оценка пароля для подсказки при регистрации (сервер проверяет сам). */
export function passwordStrength(pw: string): { score: 0 | 1 | 2 | 3; label: string } {
  if (!pw) return { score: 0, label: '' }
  let s = 0
  if (pw.length >= 8) s++
  if (/\p{L}/u.test(pw) && /\d/.test(pw)) s++
  if (pw.length >= 12 || /[^\p{L}\d]/u.test(pw)) s++
  const labels = ['Слабый', 'Слабый', 'Нормальный', 'Надёжный'] as const
  return { score: s as 0 | 1 | 2 | 3, label: labels[s] }
}

export function StrengthMeter({ pw }: { pw: string }) {
  const { score, label } = passwordStrength(pw)
  if (!pw) return null
  return (
    <div className={`strength strength--${score}`} aria-live="polite">
      <span /><span /><span />
      <em>{label}</em>
    </div>
  )
}
