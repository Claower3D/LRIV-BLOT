import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react'
import { api, ApiError, type Player, type PublicConfig } from './api'

type AuthState = {
  config: PublicConfig | null
  player: Player | null
  loading: boolean
  serverDown: boolean
  setPlayer: (p: Player | null) => void
  refresh: () => Promise<void>
  logout: () => Promise<void>
}

const AuthContext = createContext<AuthState | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const [config, setConfig] = useState<PublicConfig | null>(null)
  const [player, setPlayer] = useState<Player | null>(null)
  const [loading, setLoading] = useState(true)
  const [serverDown, setServerDown] = useState(false)

  const refresh = useCallback(async () => {
    try {
      setPlayer(await api<Player>('/api/me'))
    } catch (e) {
      setPlayer(null)
      if (e instanceof ApiError && e.status === 0) setServerDown(true)
    }
  }, [])

  useEffect(() => {
    ;(async () => {
      try {
        setConfig(await api<PublicConfig>('/api/config'))
        await refresh()
      } catch {
        setServerDown(true)
      } finally {
        setLoading(false)
      }
    })()
  }, [refresh])

  const logout = useCallback(async () => {
    await api('/api/auth/logout', { method: 'POST', body: {} }).catch(() => {})
    setPlayer(null)
  }, [])

  return (
    <AuthContext.Provider value={{ config, player, loading, serverDown, setPlayer, refresh, logout }}>
      {children}
    </AuthContext.Provider>
  )
}

export function useAuth() {
  const ctx = useContext(AuthContext)
  if (!ctx) throw new Error('useAuth outside AuthProvider')
  return ctx
}
