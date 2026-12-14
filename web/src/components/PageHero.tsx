import { useEffect, type ReactNode } from 'react'
import { Link } from 'react-router-dom'

/** Шапка внутренней страницы: хлебные крошки, заголовок, подзаголовок. */
export default function PageHero({ title, lead, meta, crumb }: { title: string; lead?: ReactNode; meta?: ReactNode; crumb?: string }) {
  // название вкладки браузера: «Раздел — LRIV BLOT»
  useEffect(() => {
    document.title = `${title} — LRIV BLOT`
    return () => { document.title = 'LRIV BLOT — карточная игра для Android и iOS' }
  }, [title])
  return (
    <header className="page-hero">
      <div className="container">
        <nav className="crumbs" aria-label="Вы здесь">
          <Link to="/">Главная</Link>
          <span aria-hidden="true">/</span>
          <span aria-current="page">{crumb ?? title}</span>
        </nav>
        <h1>{title}</h1>
        {lead && <p className="page-hero__lead">{lead}</p>}
        {meta && <p className="page-hero__meta">{meta}</p>}
      </div>
    </header>
  )
}
