import { useEffect } from 'react'

/**
 * Один общий обработчик на всю страницу: любой элемент с атрибутом data-tilt
 * наклоняется за курсором, а блик бежит за пальцем/мышью.
 * Пишет CSS-переменные --rx, --ry (наклон) и --gx, --gy (блик).
 */
export function useTilt() {
  useEffect(() => {
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return
    if (!window.matchMedia('(hover: hover)').matches) return // на телефонах наклон не нужен

    let active: HTMLElement | null = null
    let frame = 0

    const reset = (el: HTMLElement) => {
      el.style.setProperty('--rx', '0deg')
      el.style.setProperty('--ry', '0deg')
      el.removeAttribute('data-tilting')
    }

    const onMove = (e: PointerEvent) => {
      const el = (e.target as Element | null)?.closest<HTMLElement>('[data-tilt]') ?? null
      if (active && active !== el) reset(active)
      active = el
      if (!el) return
      cancelAnimationFrame(frame)
      frame = requestAnimationFrame(() => {
        const r = el.getBoundingClientRect()
        const x = (e.clientX - r.left) / r.width
        const y = (e.clientY - r.top) / r.height
        el.style.setProperty('--rx', `${(0.5 - y) * 18}deg`)
        el.style.setProperty('--ry', `${(x - 0.5) * 22}deg`)
        el.style.setProperty('--gx', `${x * 100}%`)
        el.style.setProperty('--gy', `${y * 100}%`)
        el.setAttribute('data-tilting', '')
      })
    }
    const onLeave = () => {
      if (active) reset(active)
      active = null
    }

    document.addEventListener('pointermove', onMove, { passive: true })
    document.addEventListener('pointerleave', onLeave)
    return () => {
      document.removeEventListener('pointermove', onMove)
      document.removeEventListener('pointerleave', onLeave)
      cancelAnimationFrame(frame)
    }
  }, [])
}
