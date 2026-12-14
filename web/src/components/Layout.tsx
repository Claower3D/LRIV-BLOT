import { useEffect, useState } from 'react'
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom'
import { formatChips } from '../api'
import { useAuth } from '../auth'
import { SITE } from '../config'
import { useTilt } from '../useTilt'
import Chip3D from './Chip3D'
import StoreButtons from './StoreButtons'

const NAV = [
  { to: '/rules', label: 'Правила' },
  { to: '/leaderboard', label: 'Рейтинг' },
  { to: '/tournaments', label: 'Турниры' },
  { to: '/shop', label: 'Фишки' },
  { to: '/faq', label: 'Вопросы' },
]

export default function Layout() {
  const { pathname, hash } = useLocation()
  const [menuOpen, setMenuOpen] = useState(false)
  const [scrolled, setScrolled] = useState(false)
  const { player, loading } = useAuth()
  useTilt()

  useEffect(() => {
    const onScroll = () => setScrolled(window.scrollY > 40)
    onScroll()
    window.addEventListener('scroll', onScroll, { passive: true })
    return () => window.removeEventListener('scroll', onScroll)
  }, [])

  // Прокрутка к якорю или наверх при смене страницы
  useEffect(() => {
    setMenuOpen(false)
    if (hash) document.querySelector(hash)?.scrollIntoView({ behavior: 'smooth' })
    else window.scrollTo(0, 0)
  }, [pathname, hash])

  // Блокируем прокрутку под открытым мобильным меню
  useEffect(() => {
    document.body.style.overflow = menuOpen ? 'hidden' : ''
  }, [menuOpen])

  return (
    <>
      <a className="skip" href="#main">К содержанию</a>
      <header className={`header ${scrolled || pathname !== '/' || menuOpen ? 'header--solid' : ''}`}>
        <div className="container header__inner">
          <Link to="/" className="brand" aria-label="LRIV BLOT — на главную">
            <img src="/img/app-icon.webp" alt="" width={40} height={40} />
            <span>{SITE.name}</span>
          </Link>

          <nav className={`nav ${menuOpen ? 'nav--open' : ''}`} aria-label="Основное меню">
            <div className="nav__links">
              {NAV.map((n) => <NavLink key={n.to} to={n.to}>{n.label}</NavLink>)}
            </div>
            {!loading && !player && (
              <div className="nav__auth">
                <Link to="/login" className="nav__login">Войти</Link>
                <Link to="/register" className="nav__cta">Регистрация</Link>
              </div>
            )}
          </nav>

          <div className="header__right">
            {!loading && player && (
              <Link to="/account" className="wallet" aria-label={`Профиль. Фишки: ${formatChips(player.chips)}`}>
                <Chip3D color="yellow" size={24} stack={2} tilt={45} />
                <b>{formatChips(player.chips)}</b>
                <span className="wallet__avatar">
                  {player.avatarUrl ? <img src={player.avatarUrl} alt="" referrerPolicy="no-referrer" /> : player.nickname.slice(0, 1)}
                </span>
              </Link>
            )}
            <button className="burger" aria-label="Меню" aria-expanded={menuOpen} onClick={() => setMenuOpen((v) => !v)}>
              <span /><span /><span />
            </button>
          </div>
        </div>
      </header>

      <main id="main">
        <Outlet />
      </main>

      <footer className="footer">
        <div className="container footer__grid">
          <div className="footer__brand">
            <Link to="/" className="brand">
              <img src="/img/app-icon.webp" alt="" width={44} height={44} />
              <span>{SITE.name}</span>
            </Link>
            <p>LRIV BLOT — карточная игра для Android и iOS. Играйте в паре против живых соперников.</p>
            <StoreButtons />
          </div>
          <nav className="footer__col" aria-label="Игра">
            <h3>Игра</h3>
            <Link to="/rules">Правила</Link>
            <Link to="/leaderboard">Рейтинг</Link>
            <Link to="/tournaments">Турниры</Link>
            <Link to="/shop">Фишки</Link>
          </nav>
          <nav className="footer__col" aria-label="Аккаунт">
            <h3>Аккаунт</h3>
            {player ? <Link to="/account">Профиль</Link> : <><Link to="/register">Регистрация</Link><Link to="/login">Вход</Link></>}
            <Link to="/forgot-password">Восстановить пароль</Link>
            <Link to="/delete-account">Удалить аккаунт</Link>
          </nav>
          <nav className="footer__col" aria-label="Помощь">
            <h3>Помощь</h3>
            <Link to="/faq">Частые вопросы</Link>
            <Link to="/support">Поддержка</Link>
            <Link to="/terms">Условия использования</Link>
            <Link to="/privacy">Конфиденциальность</Link>
          </nav>
        </div>
        <div className="container footer__bottom">
          <span>© {new Date().getFullYear()} {SITE.name}. Все права защищены.</span>
          <span>18+. Фишки — игровая валюта без денежной стоимости.</span>
        </div>
      </footer>
    </>
  )
}
