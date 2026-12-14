import { useEffect, useRef, useState, type ReactNode } from 'react'

function webglAvailable() {
  try {
    const c = document.createElement('canvas')
    return !!(c.getContext('webgl2') || c.getContext('webgl'))
  } catch {
    return false
  }
}

/**
 * 3D-стол на three.js. Сцена грузится отдельным файлом уже после страницы,
 * чтобы не тормозить первую загрузку. Без WebGL показывается fallback (CSS-версия).
 */
export default function Table3D({ fallback, caption }: { fallback: ReactNode; caption: ReactNode }) {
  const box = useRef<HTMLDivElement>(null)
  const [state, setState] = useState<'loading' | 'ready' | 'failed'>(() => (webglAvailable() ? 'loading' : 'failed'))

  useEffect(() => {
    if (state === 'failed' || !box.current) return
    let disposed = false
    let dispose: (() => void) | undefined
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    // ждём шрифты, чтобы буквы на картах нарисовались нужным шрифтом
    const fonts = Promise.race([document.fonts.ready, new Promise((r) => setTimeout(r, 1500))])
    Promise.all([import('../three/TableScene'), fonts])
      .then(([m]) => {
        if (disposed || !box.current) return
        dispose = m.createTableScene(box.current, { reducedMotion }).dispose
        setState('ready')
      })
      .catch(() => !disposed && setState('failed'))
    return () => {
      disposed = true
      dispose?.()
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  if (state === 'failed') return <>{fallback}</>
  return (
    <div className="table3d" role="img" aria-label="3D-стол: раздача четырёх старших козырей — валет, девятка, туз и десятка треф. Стол можно повернуть.">
      <div ref={box} className={`table3d__canvas ${state === 'ready' ? 'is-ready' : ''}`} />
      <p className="table__caption table3d__caption">{caption}</p>
    </div>
  )
}
