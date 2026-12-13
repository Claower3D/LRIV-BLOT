import { useEffect, useState } from 'react'
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom'
import { SITE } from '../config'

export default function Layout() {
  const { pathname, hash } = useLocation()
  const [menuOpen, setMenuOpen] = useState(false)
  const [scrolled, setScrolled] = useState(false)

  useEffect(() => {
    const onScroll = () => setScrolled(window.scrollY > 40)
    onScroll()
    window.addEventListener('scroll', onScroll, { passive: true })
    return () => window.removeEventListener('scroll', onScroll)
  }, [])

  // Прокрутка к якорю или наверх при смене страницы
  useEffect(() => {
    setMenuOpen(false)
    if (hash) {
      document.querySelector(hash)?.scrollIntoView({ behavior: 'smooth' })
    } else {
      window.scrollTo(0, 0)
    }
  }, [pathname, hash])

  return (
    <>
      <header className={`header ${scrolled || pathname !== '/' ? 'header--solid' : ''}`}>
        <div className="container header__inner">
          <Link to="/" className="brand">
            <img src="/img/app-icon.webp" alt="" width={40} height={40} />
            <span>{SITE.name}</span>
          </Link>
          <button
            className="burger"
            aria-label="Меню"
            aria-expanded={menuOpen}
            onClick={() => setMenuOpen((v) => !v)}
          >
            <span /><span /><span />
          </button>
          <nav className={`nav ${menuOpen ? 'nav--open' : ''}`}>
            <Link to="/#about">Об игре</Link>
            <Link to="/#cards">Сила козыря</Link>
            <Link to="/#features">Возможности</Link>
            <Link to="/#rules">Правила</Link>
            <Link to="/#download" className="nav__cta">Скачать</Link>
          </nav>
        </div>
      </header>

      <main>
        <Outlet />
      </main>

      <footer className="footer">
        <div className="container footer__inner">
          <div className="footer__brand">
            <img src="/img/app-icon.webp" alt="" width={48} height={48} />
            <div>
              <strong>{SITE.name}™</strong>
              <p>Армянский Базар Блот для Android и iOS</p>
            </div>
          </div>
          <nav className="footer__links">
            <NavLink to="/privacy">Политика конфиденциальности</NavLink>
            <NavLink to="/delete-account">Удаление аккаунта</NavLink>
            <a href={`mailto:${SITE.supportEmail}`}>{SITE.supportEmail}</a>
          </nav>
        </div>
        <div className="container footer__copy">
          © {new Date().getFullYear()} {SITE.name}. Все права защищены.
        </div>
      </footer>
    </>
  )
}
