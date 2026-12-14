import { useEffect, useRef } from 'react'
import type { Player } from '../api'
import { useAuth } from '../auth'

declare global {
  interface Window {
    google?: any
    AppleID?: any
  }
}

export type LoginResult = { player: Player; created: boolean; devLink?: string }

function loadScript(src: string): Promise<void> {
  return new Promise((resolve, reject) => {
    if (document.querySelector(`script[src="${src}"]`)) return resolve()
    const s = document.createElement('script')
    s.src = src
    s.async = true
    s.onload = () => resolve()
    s.onerror = () => reject(new Error('script'))
    document.head.appendChild(s)
  })
}

/** Кнопки «Войти через Google / Apple». Показываются, только если ключи настроены на сервере. */
export default function SocialLogin({ onToken, onError, busy }: {
  onToken: (path: string, body: unknown) => void
  onError: (msg: string) => void
  busy: boolean
}) {
  const { config } = useAuth()
  const googleBtn = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!config?.googleClientId || !googleBtn.current) return
    let cancelled = false
    loadScript('https://accounts.google.com/gsi/client')
      .then(() => {
        if (cancelled || !window.google || !googleBtn.current) return
        window.google.accounts.id.initialize({
          client_id: config.googleClientId,
          callback: (resp: { credential: string }) => onToken('/api/auth/google', { credential: resp.credential }),
        })
        window.google.accounts.id.renderButton(googleBtn.current, {
          theme: 'filled_black', size: 'large', shape: 'pill', text: 'continue_with', locale: 'ru', width: 320,
        })
      })
      .catch(() => onError('Не удалось загрузить вход через Google'))
    return () => { cancelled = true }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [config?.googleClientId])

  const apple = async () => {
    if (!config?.appleClientId) return
    try {
      await loadScript('https://appleid.cdn-apple.com/appleauth/static/jsapi/appleid/1/ru_RU/appleid.auth.js')
      window.AppleID.auth.init({
        clientId: config.appleClientId, scope: 'name email',
        redirectURI: config.appleRedirectUri || window.location.origin + '/login', usePopup: true,
      })
      const res = await window.AppleID.auth.signIn()
      onToken('/api/auth/apple', {
        idToken: res.authorization.id_token,
        firstName: res.user?.name?.firstName ?? '', lastName: res.user?.name?.lastName ?? '',
      })
    } catch (e: any) {
      if (e?.error !== 'popup_closed_by_user') onError('Не удалось войти через Apple')
    }
  }

  if (!config?.googleClientId && !config?.appleClientId) return null
  return (
    <>
      <div className="social">
        {config.googleClientId && <div ref={googleBtn} className="google-btn" />}
        {config.appleClientId && (
          <button type="button" className="apple-btn" onClick={apple} disabled={busy}>
            <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true"><path fill="currentColor" d="M16.37 12.6c-.02-2.3 1.88-3.4 1.96-3.46-1.07-1.56-2.73-1.78-3.32-1.8-1.41-.14-2.76.83-3.48.83-.72 0-1.82-.81-3-.79-1.54.02-2.97.9-3.76 2.28-1.61 2.78-.41 6.9 1.15 9.16.77 1.1 1.68 2.34 2.87 2.3 1.15-.05 1.59-.75 2.98-.75 1.39 0 1.78.75 3 .72 1.24-.02 2.03-1.12 2.78-2.23.88-1.28 1.24-2.53 1.26-2.59-.03-.01-2.42-.93-2.44-3.67ZM14.1 5.85c.63-.77 1.06-1.83.94-2.9-.91.04-2.02.61-2.67 1.37-.58.67-1.1 1.76-.96 2.8 1.02.08 2.06-.52 2.69-1.27Z" /></svg>
            Продолжить с Apple
          </button>
        )}
      </div>
      <div className="or"><span>или по почте</span></div>
    </>
  )
}
