// Текстуры для 3D-сцены рисуются на canvas прямо в браузере — никаких картинок
// скачивать не нужно, и они в точности повторяют стиль карт и фишек сайта.
import * as THREE from 'three'

const RED_SUITS = new Set(['♥', '♦'])
const FACE: Record<string, string> = { J: 'В', Q: 'Д', K: 'К', A: 'Т' }
const SERIF = '"Playfair Display", Georgia, serif'

function canvas(w: number, h: number) {
  const c = document.createElement('canvas')
  c.width = w
  c.height = h
  return [c, c.getContext('2d')!] as const
}

function toTexture(c: HTMLCanvasElement, renderer: THREE.WebGLRenderer) {
  const t = new THREE.CanvasTexture(c)
  t.colorSpace = THREE.SRGBColorSpace
  t.anisotropy = renderer.capabilities.getMaxAnisotropy()
  return t
}

function roundRect(g: CanvasRenderingContext2D, x: number, y: number, w: number, h: number, r: number) {
  g.beginPath()
  g.moveTo(x + r, y)
  g.arcTo(x + w, y, x + w, y + h, r)
  g.arcTo(x + w, y + h, x, y + h, r)
  g.arcTo(x, y + h, x, y, r)
  g.arcTo(x, y, x + w, y, r)
  g.closePath()
}

export const CARD_W = 512
export const CARD_H = 716

const SUIT_CODE: Record<string, string> = { '♠': 'S', '♥': 'H', '♦': 'D', '♣': 'C' }
const loader = new THREE.TextureLoader()

function artTexture(url: string, renderer: THREE.WebGLRenderer) {
  const t = loader.load(url)
  t.colorSpace = THREE.SRGBColorSpace
  t.anisotropy = renderer.capabilities.getMaxAnisotropy()
  return t
}

/** Лицо карты — нарисованная колода LRIV BLOT (та же, что в приложении). */
export function cardFace(rank: string, suit: string, renderer: THREE.WebGLRenderer) {
  return artTexture(`/cards/${rank === '10' ? 'T' : rank}${SUIT_CODE[suit] ?? 'S'}.webp`, renderer)
}

/** Рубашка из колоды. */
export function cardBack(renderer: THREE.WebGLRenderer) {
  return artTexture('/cards/back.webp', renderer)
}

/** Старое лицо карты, нарисованное на canvas (запасной вариант). */
export function cardFaceCanvas(rank: string, suit: string, renderer: THREE.WebGLRenderer) {
  const [c, g] = canvas(CARD_W, CARD_H)
  const ink = RED_SUITS.has(suit) ? '#b3122a' : '#1d120c'
  const shown = FACE[rank] ?? rank

  const bg = g.createLinearGradient(0, 0, CARD_W * 0.4, CARD_H)
  bg.addColorStop(0, '#fffdf6')
  bg.addColorStop(0.5, '#fbf4e4')
  bg.addColorStop(1, '#eedfbd')
  g.fillStyle = bg
  g.fillRect(0, 0, CARD_W, CARD_H)

  // двойная золотая рамка
  g.strokeStyle = 'rgba(154,106,18,.85)'
  g.lineWidth = 5
  roundRect(g, 22, 22, CARD_W - 44, CARD_H - 44, 22)
  g.stroke()
  g.strokeStyle = 'rgba(154,106,18,.35)'
  g.lineWidth = 2
  roundRect(g, 32, 32, CARD_W - 64, CARD_H - 64, 16)
  g.stroke()

  // индексы по углам
  const corner = (rot: boolean) => {
    g.save()
    if (rot) {
      g.translate(CARD_W, CARD_H)
      g.rotate(Math.PI)
    }
    g.fillStyle = ink
    g.textAlign = 'center'
    g.font = `900 78px ${SERIF}`
    g.fillText(shown, 82, 118)
    g.font = `64px ${SERIF}`
    g.fillText(suit, 82, 180)
    g.restore()
  }
  corner(false)
  corner(true)

  g.textAlign = 'center'
  g.textBaseline = 'middle'
  if (rank === 'J' || rank === 'Q' || rank === 'K') {
    const fx = 130, fy = 190, fw = CARD_W - 260, fh = CARD_H - 380
    const fg = g.createLinearGradient(0, fy, 0, fy + fh)
    fg.addColorStop(0, 'rgba(233,185,73,.25)')
    fg.addColorStop(1, 'rgba(233,185,73,.06)')
    g.fillStyle = fg
    g.fillRect(fx, fy, fw, fh)
    g.strokeStyle = 'rgba(154,106,18,.8)'
    g.lineWidth = 4
    g.strokeRect(fx, fy, fw, fh)
    g.fillStyle = ink
    g.font = `900 190px ${SERIF}`
    g.fillText(shown, CARD_W / 2, CARD_H / 2 - 30)
    g.font = `110px ${SERIF}`
    g.fillText(suit, CARD_W / 2, CARD_H / 2 + 110)
  } else {
    g.fillStyle = ink
    g.font = `270px ${SERIF}`
    g.fillText(suit, CARD_W / 2, CARD_H / 2 + 10)
  }
  return toTexture(c, renderer)
}

/** Старая рубашка на canvas (запасной вариант). */
export function cardBackCanvas(renderer: THREE.WebGLRenderer) {
  const [c, g] = canvas(CARD_W, CARD_H)
  g.fillStyle = '#fbf4e4'
  g.fillRect(0, 0, CARD_W, CARD_H)
  const x = 26, y = 26, w = CARD_W - 52, h = CARD_H - 52
  const rg = g.createRadialGradient(CARD_W / 2, CARD_H / 2, 40, CARD_W / 2, CARD_H / 2, CARD_H * 0.6)
  rg.addColorStop(0, '#c8213a')
  rg.addColorStop(1, '#6e0a14')
  g.save()
  roundRect(g, x, y, w, h, 20)
  g.fillStyle = rg
  g.fill()
  g.clip()
  g.strokeStyle = 'rgba(233,185,73,.55)'
  g.lineWidth = 3
  for (let i = -CARD_H; i < CARD_W + CARD_H; i += 30) {
    g.beginPath(); g.moveTo(i, 0); g.lineTo(i + CARD_H, CARD_H); g.stroke()
    g.beginPath(); g.moveTo(i, CARD_H); g.lineTo(i + CARD_H, 0); g.stroke()
  }
  g.restore()
  g.strokeStyle = '#e9b949'
  g.lineWidth = 7
  roundRect(g, x, y, w, h, 20)
  g.stroke()
  // медальон
  const mg = g.createLinearGradient(0, CARD_H / 2 - 90, 0, CARD_H / 2 + 90)
  mg.addColorStop(0, '#fff1bd')
  mg.addColorStop(0.5, '#e9b949')
  mg.addColorStop(1, '#9a6a12')
  g.beginPath()
  g.arc(CARD_W / 2, CARD_H / 2, 92, 0, Math.PI * 2)
  g.fillStyle = mg
  g.fill()
  g.lineWidth = 8
  g.strokeStyle = '#fbf4e4'
  g.stroke()
  g.fillStyle = '#23140c'
  g.font = `900 84px ${SERIF}`
  g.textAlign = 'center'
  g.textBaseline = 'middle'
  g.fillText('LB', CARD_W / 2, CARD_H / 2 + 4)
  return toTexture(c, renderer)
}

export type ChipPalette = { base: string; dark: string; stripe: string }
export const CHIP_COLORS: Record<string, ChipPalette> = {
  red: { base: '#b3122a', dark: '#6e0a14', stripe: '#ffffff' },
  black: { base: '#1f1712', dark: '#050302', stripe: '#f4efe6' },
  green: { base: '#0f6a4a', dark: '#063523', stripe: '#ffffff' },
  yellow: { base: '#f2b81e', dark: '#a8740c', stripe: '#fff7e0' },
}

/** Верх фишки: полосы по краю, кольцо, центр. */
export function chipTop(p: ChipPalette, renderer: THREE.WebGLRenderer) {
  const S = 256
  const [c, g] = canvas(S, S)
  const cx = S / 2
  g.fillStyle = p.base
  g.beginPath(); g.arc(cx, cx, cx, 0, Math.PI * 2); g.fill()
  // 8 полос по краю
  g.fillStyle = p.stripe
  for (let i = 0; i < 8; i++) {
    const a = (i / 8) * Math.PI * 2
    g.beginPath()
    g.moveTo(cx, cx)
    g.arc(cx, cx, cx, a, a + 0.25)
    g.closePath()
    g.fill()
  }
  g.fillStyle = p.base
  g.beginPath(); g.arc(cx, cx, cx * 0.7, 0, Math.PI * 2); g.fill()
  g.strokeStyle = p.stripe
  g.lineWidth = 5
  g.setLineDash([10, 8])
  g.beginPath(); g.arc(cx, cx, cx * 0.62, 0, Math.PI * 2); g.stroke()
  g.setLineDash([])
  g.lineWidth = 3
  g.beginPath(); g.arc(cx, cx, cx * 0.5, 0, Math.PI * 2); g.stroke()
  g.fillStyle = p.stripe === '#fff7e0' ? '#3b2406' : '#e9b949'
  g.font = `900 52px ${SERIF}`
  g.textAlign = 'center'
  g.textBaseline = 'middle'
  g.fillText('LB', cx, cx + 3)
  return toTexture(c, renderer)
}

/** Бортик фишки: полосатая лента. */
export function chipSide(p: ChipPalette, renderer: THREE.WebGLRenderer) {
  const [c, g] = canvas(512, 32)
  g.fillStyle = p.dark
  g.fillRect(0, 0, 512, 32)
  g.fillStyle = p.stripe
  for (let i = 0; i < 8; i++) g.fillRect(i * 64 + 6, 0, 18, 32)
  return toTexture(c, renderer)
}

/** Сукно стола: бархат с виньеткой и тиснёным ромбом. */
export function felt(renderer: THREE.WebGLRenderer) {
  const S = 1024
  const [c, g] = canvas(S, S)
  const rg = g.createRadialGradient(S / 2, S / 2, 40, S / 2, S / 2, S / 2)
  rg.addColorStop(0, '#9a1325')
  rg.addColorStop(0.6, '#5a0712')
  rg.addColorStop(1, '#2c0208')
  g.fillStyle = rg
  g.fillRect(0, 0, S, S)
  // ворс
  const img = g.getImageData(0, 0, S, S)
  for (let i = 0; i < img.data.length; i += 4) {
    const n = (Math.random() - 0.5) * 14
    img.data[i] += n
    img.data[i + 1] += n * 0.4
    img.data[i + 2] += n * 0.4
  }
  g.putImageData(img, 0, 0)
  g.fillStyle = 'rgba(0,0,0,.16)'
  g.font = `300px ${SERIF}`
  g.textAlign = 'center'
  g.textBaseline = 'middle'
  g.fillText('♦', S / 2, S / 2)
  return toTexture(c, renderer)
}
