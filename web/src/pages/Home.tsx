import { Link } from 'react-router-dom'
import Chip3D, { type ChipColor } from '../components/Chip3D'
import PlayingCard, { type Suit } from '../components/PlayingCard'
import StoreButtons from '../components/StoreButtons'
import TrumpFan from '../components/TrumpFan'
import Table3D from '../components/Table3D'

const HERO_HAND: { rank: string; suit: Suit }[] = [
  { rank: 'J', suit: '♣' },
  { rank: '9', suit: '♣' },
  { rank: 'A', suit: '♣' },
  { rank: '10', suit: '♣' },
]

const FEATURES: { rank: string; suit: Suit; title: string; text: string }[] = [
  { rank: 'A', suit: '♠', title: 'Онлайн 2 на 2', text: 'Садитесь за стол с другом или найдите партнёра и соперников за пару секунд.' },
  { rank: 'K', suit: '♥', title: 'Турниры', text: 'Регулярные турниры с сеткой участников и наградами для лучших пар.' },
  { rank: 'Q', suit: '♦', title: 'Рейтинг', text: 'Каждая партия двигает вас в таблице лидеров — видно, кто за столом главный.' },
  { rank: 'J', suit: '♣', title: 'Игра с ботами', text: 'Нет соперников онлайн? Тренируйтесь с ботами, которые знают все правила.' },
  { rank: '10', suit: '♠', title: 'Честная игра', text: 'Каждый ход проверяет сервер, а чужие карты никогда не попадают на ваш телефон.' },
  { rank: '9', suit: '♥', title: 'Партия не пропадёт', text: 'Пропала связь — возвращайтесь за свой стол, игра продолжится с того же хода.' },
]

const CHIP_COLORS: ChipColor[] = ['red', 'black', 'green', 'yellow', 'red']

const RULES = [
  { title: 'Раздача', text: '32 карты от семёрки до туза. Четыре игрока, две пары — партнёры сидят друг напротив друга.' },
  { title: 'Базар', text: 'Игроки по очереди торгуются: сколько очков возьмёт команда и что будет козырем — масть, бой или все козыря.' },
  { title: 'Бонусы', text: 'Терц, 50, 100, четвёрки и блот-реблот приносят дополнительные очки — главное объявить вовремя.' },
  { title: 'Розыгрыш', text: 'Ходите в масть, а если её нет — бейте козырем. Взятки и комбинации идут в общий счёт.' },
  { title: 'Расчёт', text: 'Команда, взявшая базар, должна набрать обещанное. Не набрала — очки достаются соперникам. Игра до 355.' },
]

export default function Home() {
  return (
    <>
      {/* ---------- Первый экран: стол и раздача ---------- */}
      <section className="hero">
        <div className="hero__bg" style={{ backgroundImage: 'url(/img/banner.webp)' }} aria-hidden="true" />
        <div className="container hero__grid">
          <div className="hero__copy">
            <h1 className="emboss">LRIV BLOT</h1>
            <p className="hero__tag">Настоящий блот — у вас в телефоне</p>
            <p className="hero__lead">
              Торговля, козыри, блот-реблот и капут — всё как за настоящим столом. Играйте в паре
              с другом против живых соперников на Android и iOS.
            </p>
            <div className="hero__ctas">
              <Link className="btn btn--lg" to="/register">Создать аккаунт</Link>
              <Link className="btn btn--lg btn--ghost" to="/rules">Правила игры</Link>
            </div>
            <StoreButtons />
          </div>

          <Table3D
            caption={<>Четыре старших козыря — 55 очков на руке. Покрутите стол.</>}
            fallback={
            <div className="table" aria-label="Четыре старших козыря: валет, девятка, туз и десятка треф" role="img">
              <div className="table__felt" />
              <div className="table__deck" aria-hidden="true" />
              <div className="table__chips" aria-hidden="true">
                <Chip3D color="red" size={46} stack={6} tilt={58} />
                <Chip3D color="black" size={46} stack={4} tilt={58} />
                <Chip3D color="yellow" size={46} stack={8} tilt={58} />
              </div>
              <div className="hand" aria-hidden="true">
                {HERO_HAND.map((c, i) => (
                  <PlayingCard key={c.rank} rank={c.rank} suit={c.suit} className="hand__card" style={{ ['--i' as string]: i }} />
                ))}
              </div>
              <p className="table__caption">Четыре старших козыря — 55 очков на руке</p>
            </div>
            }
          />
        </div>
      </section>

      {/* ---------- Об игре ---------- */}
      <section id="about" className="about">
        <div className="container about__grid">
          <div className="about__text">
            <h2>Стол, за которым хочется остаться</h2>
            <p>
              Блот в Армении — это не просто карты. Это вечер с друзьями, громкий базар,
              спор о последней взятке и партнёр, которого понимаешь по одному взгляду.
            </p>
            <p>
              LRIV BLOT переносит эту атмосферу в телефон: бархат, золото, быстрые партии
              и полные правила без упрощений.
            </p>
          </div>
          <figure className="phone">
            <div className="phone__body">
              <img src="/img/main-menu.webp" alt="Главное меню LRIV BLOT: Играть, Турнир, Настройки" loading="lazy" />
            </div>
          </figure>
        </div>
      </section>

      {/* ---------- Сила козыря (интерактив) ---------- */}
      <section id="cards" className="felt-section">
        <div className="container">
          <header className="sec-head">
            <h2>Сила козыря</h2>
            <p>Переключите масть и посмотрите, как меняются старшинство и очки карт.</p>
          </header>
          <TrumpFan />
        </div>
      </section>

      {/* ---------- Возможности: колода карт ---------- */}
      <section id="features" className="features-section">
        <div className="container">
          <header className="sec-head">
            <h2>Что ждёт за столом</h2>
          </header>
          <div className="deck-grid">
            {FEATURES.map((f) => (
              <PlayingCard key={f.title} rank={f.rank} suit={f.suit} className="pcard--feature">
                <span className="feature__suit" aria-hidden="true">{f.suit}</span>
                <h3>{f.title}</h3>
                <p>{f.text}</p>
              </PlayingCard>
            ))}
          </div>
        </div>
      </section>

      {/* ---------- Правила: дорожка из фишек ---------- */}
      <section id="rules" className="rules-section">
        <div className="container">
          <header className="sec-head">
            <h2>Как идёт партия</h2>
            <p>Коротко о главном. Все детали — базар, контра, капут, кананч и подсчёт очков — на странице правил.</p>
          </header>
          <ol className="path">
            {RULES.map((r, i) => (
              <li key={r.title} className="path__step">
                <Chip3D className="path__chip" color={CHIP_COLORS[i]} size={64} tilt={26} label={i + 1} spin />
                <div>
                  <h3>{r.title}</h3>
                  <p>{r.text}</p>
                </div>
              </li>
            ))}
          </ol>
          <div className="center-cta"><Link className="btn" to="/rules">Полные правила и калькулятор очков</Link></div>
        </div>
      </section>

      {/* ---------- Скачать: стёганая кожа ---------- */}
      <section id="download" className="download">
        <div className="container">
          <div className="leather">
            <img className="leather__icon" src="/img/app-icon.webp" alt="Иконка приложения LRIV BLOT" width={168} height={168} loading="lazy" />
            <div className="leather__text">
              <h2>Ваше место за столом свободно</h2>
              <p>LRIV BLOT скоро выйдет в App Store и Google Play.</p>
              <StoreButtons />
            </div>
          </div>
        </div>
      </section>
    </>
  )
}
