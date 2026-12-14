// Обращения к Go-серверу. Сессия хранится в httpOnly-cookie, поэтому токен
// на сайте нигде не сохраняется — браузер отправляет cookie сам.

export type Player = {
  id: number
  nickname: string
  email?: string
  avatarUrl: string
  chips: number
  rating: number
  providers: string[]
  emailVerified: boolean
  hasPassword: boolean
  createdAt: string
}

export type PublicConfig = {
  googleClientId: string
  appleClientId: string
  appleRedirectUri: string
  devLogin: boolean
  paymentsMode: string
  signupBonus: number
  emailConfigured: boolean
  db: boolean
}

export type ChipPackage = {
  id: string
  title: string
  chips: number
  bonusPct: number
  amountCents: number
  currency: string
  badge?: string
}

export type ChipTx = { id: number; delta: number; balanceAfter: number; reason: string; createdAt: string }

export class ApiError extends Error {
  constructor(public status: number, message: string, public field?: string) {
    super(message)
  }
}

export async function api<T>(path: string, init?: { method?: string; body?: unknown }): Promise<T> {
  let res: Response
  try {
    res = await fetch(path, {
      method: init?.method ?? 'GET',
      credentials: 'same-origin',
      headers: init?.body !== undefined ? { 'Content-Type': 'application/json' } : undefined,
      body: init?.body !== undefined ? JSON.stringify(init.body) : undefined,
    })
  } catch {
    throw new ApiError(0, 'Сервер недоступен. Проверьте, что он запущен.')
  }
  const data = await res.json().catch(() => ({}))
  if (!res.ok) throw new ApiError(res.status, data.error || 'Ошибка сервера', data.field)
  return data as T
}

const nf = new Intl.NumberFormat('ru-RU')
export const formatChips = (n: number) => nf.format(n)
const SYMBOL: Record<string, string> = { KZT: '₸', AMD: '֏', RUB: '₽', USD: '$', EUR: '€' }
export const formatPrice = (cents: number, currency: string) => {
  const value = cents / 100
  const num = new Intl.NumberFormat('ru-RU', { maximumFractionDigits: Number.isInteger(value) ? 0 : 2, minimumFractionDigits: Number.isInteger(value) ? 0 : 2 }).format(value)
  return `${num}\u00a0${SYMBOL[currency] ?? currency}`
}
