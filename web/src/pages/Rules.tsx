import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import PageHero from '../components/PageHero'
import ScoreCalculator from '../components/ScoreCalculator'
import {
  CARD_VALUES, FOURS_BOY_GAME, FOURS_TRUMP_GAME, MULTIPLIERS, ORDER_PLAIN, ORDER_TRUMP, SEQUENCES,
} from '../lib/blot'

const SECTIONS = [
  { id: 'basics', title: 'Коротко об игре' },
  { id: 'cards', title: 'Карты и их сила' },
  { id: 'deal', title: 'Раздача' },
  { id: 'bazar', title: 'Базар' },
  { id: 'play', title: 'Розыгрыш' },
  { id: 'combos', title: 'Комбинации' },
  { id: 'scoring', title: 'Подсчёт очков' },
  { id: 'calculator', title: 'Калькулятор раздачи' },
  { id: 'match', title: 'Конец партии' },
  { id: 'glossary', title: 'Словарь блотиста' },
  { id: 'variants', title: 'Варианты правил' },
]

const RU: Record<string, string> = { J: 'В', Q: 'Д', K: 'К', A: 'Т' }
const NAMES: Record<string, string> = { J: 'валет', Q: 'дама', K: 'король', A: 'туз' }

/** Маленькая карта для схем в правилах: крупная буква достоинства и масть. */
function MiniCard({ rank, suit }: { rank: string; suit: string }) {
  const red = suit === '♥' || suit === '♦'
  return (
    <span className={`minicard ${red ? 'minicard--red' : ''}`} role="img" aria-label={`${NAMES[rank] ?? rank} ${suit}`}>
      <b>{RU[rank] ?? rank}</b>
      <i>{suit}</i>
    </span>
  )
}

function MiniCards({ cards, suit = '♥', ranked = false }: { cards: string[]; suit?: string; ranked?: boolean }) {
  return (
    <div className={`mini-cards ${ranked ? 'mini-cards--ranked' : ''}`}>
      {cards.map((r) => <MiniCard key={r} rank={r} suit={suit} />)}
    </div>
  )
}

/** Подсвечивает в оглавлении раздел, который сейчас на экране. */
function useActiveSection() {
  const [active, setActive] = useState(SECTIONS[0].id)
  useEffect(() => {
    const io = new IntersectionObserver(
      (entries) => {
        const vis = entries.filter((e) => e.isIntersecting).sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top)
        if (vis[0]) setActive(vis[0].target.id)
      },
      { rootMargin: '-90px 0px -65% 0px' },
    )
    SECTIONS.forEach((s) => {
      const el = document.getElementById(s.id)
      if (el) io.observe(el)
    })
    return () => io.disconnect()
  }, [])
  return active
}

export default function Rules() {
  const active = useActiveSection()

  return (
    <>
      <PageHero
        title="Правила игры LRIV BLOT"
        lead="Полные правила армянского блота, по которым играют за столами LRIV BLOT: от раздачи и базара до контры, капота и подсчёта очков."
        meta={<>Читается за 10 минут. В конце — пример подсчёта и калькулятор.</>}
      />

      <div className="container rules-layout">
        <nav className="toc" aria-label="Содержание">
          <p className="toc__title">Содержание</p>
          <ol>
            {SECTIONS.map((s) => (
              <li key={s.id}>
                <a href={`#${s.id}`} className={active === s.id ? 'is-active' : ''}>{s.title}</a>
              </li>
            ))}
          </ol>
        </nav>

        <article className="rules-body">
          {/* ---------- 1 ---------- */}
          <section id="basics" className="rule-sec">
            <h2>Коротко об игре</h2>
            <div className="facts">
              <div><b>4</b><span>игрока</span></div>
              <div><b>2</b><span>пары, партнёры напротив</span></div>
              <div><b>32</b><span>карты, от семёрки до туза</span></div>
              <div><b>301</b><span>очко — обычная цель партии</span></div>
            </div>
            <p>
              Базар Блот — армянская разновидность белота. Главное отличие от французского оригинала — <b>базар</b>:
              перед розыгрышем пары торгуются, кто сколько очков возьмёт и какая масть будет козырем.
              Пара, предложившая больше, должна выполнить своё обещание, иначе очки уходят соперникам.
            </p>
            <p>
              Партия состоит из нескольких раздач. Очки копятся, и побеждает пара, первой набравшая
              оговорённую сумму: 101, 151, 201 или 301.
            </p>
          </section>

          {/* ---------- 2 ---------- */}
          <section id="cards" className="rule-sec">
            <h2>Карты и их сила</h2>
            <p>Сила и стоимость карты зависят от того, козырная ли у неё масть.</p>

            <h3>Старшинство в козыре</h3>
            <MiniCards cards={ORDER_TRUMP} suit="♣" ranked />
            <p className="muted">Валет и девятка поднимаются на самый верх: козырной валет бьёт любую карту.</p>

            <h3>Старшинство в остальных мастях и в игре без козыря</h3>
            <MiniCards cards={ORDER_PLAIN} suit="♥" ranked />

            <h3>Стоимость карт</h3>
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr><th>Карта</th><th>Козырь</th><th>Не козырь</th><th>Без козыря (бой)</th></tr>
                </thead>
                <tbody>
                  {CARD_VALUES.map((c) => (
                    <tr key={c.rank}>
                      <td>{c.name}</td>
                      <td className={c.trump >= 14 ? 'hl' : ''}>{c.trump}</td>
                      <td>{c.plain}</td>
                      <td className={c.boy === 19 ? 'hl' : ''}>{c.boy}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="callout">
              <b>162 очка в раздаче.</b> Карты стоят 152 очка, и ещё 10 получает пара, взявшая последнюю взятку.
              В записи всё делится на 10, поэтому раздача — это <b>16 «больших» очков</b>, или «сай».
            </div>
          </section>

          {/* ---------- 3 ---------- */}
          <section id="deal" className="rule-sec">
            <h2>Раздача</h2>
            <ol className="steps">
              <li>Первого сдающего выбирают жребием, дальше сдача переходит по кругу к следующему игроку.</li>
              <li>Каждый получает <b>8 карт</b>. Прикупа и открытой карты нет.</li>
              <li>Первым говорит в базаре и первым ходит игрок <b>слева от сдающего</b>.</li>
            </ol>
          </section>

          {/* ---------- 4 ---------- */}
          <section id="bazar" className="rule-sec">
            <h2>Базар</h2>
            <p>
              Игроки по очереди делают заявку или говорят «пас». Заявка — это число и масть, например
              «9 пик». Она значит: <b>наша пара наберёт не меньше 90 очков</b>, а пики будут козырем.
            </p>
            <ul className="bullets">
              <li>Торговля открывается с <b>8</b>. Каждая следующая заявка — минимум на единицу больше.</li>
              <li>Масти в базаре равны: «8 пик» не старше «8 червей». Решает только число.</li>
              <li>Вместо масти можно заявить <b>бой</b> — игру без козыря.</li>
              <li>Спасовавший может вернуться в торговлю на следующем круге.</li>
              <li>Можно поднять заявку партнёра: если партнёр сказал «9 пик», вы можете сказать «11 пик».</li>
              <li>Если в начале все четверо спасовали — карты пересдаются.</li>
              <li>Базар заканчивается, когда после последней заявки все остальные сказали «пас».</li>
            </ul>

            <h3>Как это звучит за столом</h3>
            <div className="bazar-chat" aria-label="Пример базара">
              <p><span>Юг</span>8 червей</p>
              <p><span>Запад</span>9 пик</p>
              <p><span>Север</span>пас</p>
              <p><span>Восток</span>пас</p>
              <p><span>Юг</span>10 червей</p>
              <p><span>Запад</span>пас</p>
              <p><span>Север</span>пас</p>
              <p className="is-hot"><span>Восток</span>Контра!</p>
              <p className="is-result">Контракт: 10 червей у пары Юг–Север, с контрой (ставка ×2)</p>
            </div>

            <h3>Контра и реконтра</h3>
            <p>
              <b>Контра</b> — вызов: «не выполните». Её говорит любой игрок соперничающей пары, вне очереди, пока его
              партнёр не сделал свою заявку. Контра сразу заканчивает базар и удваивает ставку. Заказавшая пара
              может ответить <b>реконтрой</b> — тогда ставка умножается на 4. Менять заявку после контры нельзя.
            </p>
            <div className="table-wrap">
              <table className="data-table data-table--narrow">
                <thead><tr><th></th><th>Без контры</th><th>Контра</th><th>Реконтра</th></tr></thead>
                <tbody>
                  <tr><td>Игра с козырем</td><td>×{MULTIPLIERS.trump.none}</td><td>×{MULTIPLIERS.trump.kontra}</td><td>×{MULTIPLIERS.trump.rekontra}</td></tr>
                  <tr><td>Бой (без козыря)</td><td>×{MULTIPLIERS.boy.none}</td><td>×{MULTIPLIERS.boy.kontra}</td><td>×{MULTIPLIERS.boy.rekontra}</td></tr>
                </tbody>
              </table>
            </div>

            <h3>Заявка на капот</h3>
            <p>
              Можно заявить <b>капот</b> — обещание взять все 8 взяток. После такой заявки торговаться
              можно только капотом с большим числом.
            </p>
          </section>

          {/* ---------- 5 ---------- */}
          <section id="play" className="rule-sec">
            <h2>Розыгрыш</h2>
            <p>Восемь взяток, по одной карте от каждого игрока. Взятку забирает старшая карта масти хода или старший козырь. Кто взял — тот ходит следующим.</p>
            <div className="obligations">
              <div>
                <h4>Есть масть хода</h4>
                <p>Ходите в масть — любой картой этой масти.</p>
              </div>
              <div>
                <h4>Масти нет, взятку держит соперник</h4>
                <p>Обязательно бейте козырем. Если соперник уже бил козырем — перебейте его, если можете.</p>
              </div>
              <div>
                <h4>Масти нет, взятку держит партнёр</h4>
                <p>Можно скинуть любую карту — козырять не обязательно.</p>
              </div>
              <div>
                <h4>Ход в козырь</h4>
                <p>Нужно перебить старший козырь на столе, если можете, — даже карту партнёра.</p>
              </div>
            </div>
            <p className="muted">В бое козырей нет: ходите в масть, а если её нет — скидывайте любую карту.</p>
          </section>

          {/* ---------- 6 ---------- */}
          <section id="combos" className="rule-sec">
            <h2>Комбинации</h2>
            <p>Комбинации — бонусные очки за удачные карты на руке. Последовательности идут в порядке 7, 8, 9, 10, В, Д, К, Т.</p>
            <div className="combos">
              {SEQUENCES.map((c) => (
                <div key={c.name} className="combo">
                  <div className="mini-cards mini-cards--tight">
                    {c.cards.map((k) => <MiniCard key={k.rank} rank={k.rank} suit={k.suit} />)}
                  </div>
                  <div><b>{c.name}</b> — {c.points} очков<br /><span className="muted">{c.note}</span></div>
                </div>
              ))}
              <div className="combo">
                <div className="mini-cards mini-cards--tight">
                  <MiniCard rank="K" suit="♣" />
                  <MiniCard rank="Q" suit="♣" />
                </div>
                <div><b>Бела</b> — 20 очков<br /><span className="muted">Король и дама козыря у одного игрока. В бое не бывает.</span></div>
              </div>
            </div>

            <h3>Каре — четыре одинаковые карты</h3>
            <div className="fours">
              <div>
                <p className="fours__title">В игре с козырем</p>
                {FOURS_TRUMP_GAME.map((f) => <p key={f.rank}><span>{f.name}</span><b>{f.points}</b></p>)}
              </div>
              <div>
                <p className="fours__title">В бое</p>
                {FOURS_BOY_GAME.map((f) => <p key={f.rank}><span>{f.name}</span><b>{f.points}</b></p>)}
              </div>
            </div>
            <p className="muted">Четыре восьмёрки и четыре семёрки очков не дают. Любое каре старше любой последовательности.</p>

            <h3>Как объявлять и кому засчитывают</h3>
            <ul className="bullets">
              <li>Комбинацию объявляют <b>до своего первого хода</b>, а показывают — до второго. Не показал вовремя — комбинация сгорает.</li>
              <li>Сравниваются самые сильные комбинации пар. Засчитываются <b>все</b> комбинации пары-победителя, у соперников — ни одной.</li>
              <li>При равенстве старше: каре, затем более длинная последовательность, затем с более высокой старшей картой, затем козырная, затем у игрока, сидящего ближе к сдающему по ходу игры.</li>
              <li><b>Бела засчитывается всегда</b> — независимо от других комбинаций.</li>
              <li>Очки комбинаций идут в выполнение контракта.</li>
            </ul>
          </section>

          {/* ---------- 7 ---------- */}
          <section id="scoring" className="rule-sec">
            <h2>Подсчёт очков</h2>
            <p>
              После раздачи каждая пара считает очки во взятках и делит на 10 — это её <b>сай</b>. Вместе у пар всегда 16 сай.
              Контракт выполнен, если очки взяток заказавшей пары плюс её засчитанные комбинации не меньше заявки × 10.
            </p>
            <div className="score-cases">
              <div className="score-case">
                <h4>Контракт выполнен</h4>
                <p>Заказавшая пара записывает <b>ставку × множитель + свои сай + свои комбинации</b>.</p>
                <p>Соперники записывают свои сай и свои комбинации.</p>
              </div>
              <div className="score-case">
                <h4>Выполнен с контрой</h4>
                <p>Заказавшая пара забирает всё: <b>ставка × множитель + 16 + комбинации обеих пар</b>.</p>
                <p>Соперники не записывают ничего.</p>
              </div>
              <div className="score-case score-case--bad">
                <h4>Не выполнен — «внутри»</h4>
                <p>Заказавшая пара получает 0.</p>
                <p>Соперники записывают <b>ставку × множитель + 16 + комбинации обеих пар</b>.</p>
              </div>
              <div className="score-case score-case--gold">
                <h4>Капот</h4>
                <p>Пара взяла все 8 взяток — вместо 16 считается <b>25</b>.</p>
              </div>
            </div>

            <h3>Пример</h3>
            <div className="example">
              <p>Контракт — <b>10 червей</b>. Юг–Север взяли 98 очков и показали терц (20). Восток–Запад взяли 64.</p>
              <ol>
                <li>Проверка: 98 + 20 = 118 ≥ 100 — контракт выполнен.</li>
                <li>Сай: 98 → 10 у Юга–Севера, 16 − 10 = 6 у Востока–Запада.</li>
                <li>Юг–Север: 10 + 10 + 2 = <b>22</b>. Восток–Запад: <b>6</b>.</li>
              </ol>
              <p>Если бы Юг–Север взяли только 72 и без комбинаций — это «внутри»: Восток–Запад записали бы 10 + 16 = <b>26</b>.</p>
            </div>
          </section>

          {/* ---------- 8 ---------- */}
          <section id="calculator" className="rule-sec">
            <h2>Калькулятор раздачи</h2>
            <p>Введите итоги раздачи — калькулятор посчитает очки по правилам стола LRIV BLOT и покажет, откуда взялась каждая цифра.</p>
            <ScoreCalculator />
          </section>

          {/* ---------- 9 ---------- */}
          <section id="match" className="rule-sec">
            <h2>Конец партии</h2>
            <ul className="bullets">
              <li>Партия идёт до оговорённой суммы: <b>101, 151, 201 или 301</b>. В LRIV BLOT цель выбирается при создании стола.</li>
              <li>Побеждает пара, первой достигшая цели.</li>
              <li>Лидер не может закончить партию проигранной раздачей: если он сел «внутри», а соперник обогнал его по очкам, побеждает соперник.</li>
            </ul>
          </section>

          {/* ---------- 10 ---------- */}
          <section id="glossary" className="rule-sec">
            <h2>Словарь блотиста</h2>
            <dl className="glossary">
              <dt>Базар</dt><dd>Торговля перед розыгрышем — отсюда и название игры.</dd>
              <dt>Бой</dt><dd>Игра без козыря. Туз стоит 19, ставка удваивается.</dd>
              <dt>Бела</dt><dd>Король и дама козыря у одного игрока — 20 очков.</dd>
              <dt>Терц, полтинник, сотня</dt><dd>Последовательности из 3, 4 и 5 карт одной масти.</dd>
              <dt>Каре</dt><dd>Четыре одинаковые карты, например четыре валета — 200.</dd>
              <dt>Контра / реконтра</dt><dd>Удвоение и учетверение ставки.</dd>
              <dt>Капот</dt><dd>Все 8 взяток у одной пары.</dd>
              <dt>Сай</dt><dd>«Большие» очки — малые, делённые на 10. В раздаче 16 сай.</dd>
              <dt>Внутри</dt><dd>Заказавшая пара не выполнила контракт и не получает ничего.</dd>
            </dl>
          </section>

          {/* ---------- 11 ---------- */}
          <section id="variants" className="rule-sec">
            <h2>Варианты правил</h2>
            <p>
              Блот — народная игра, и в разных дворах и клубах детали отличаются. Вот самые частые варианты —
              в частных столах LRIV BLOT их можно будет включить в настройках.
            </p>
            <ul className="bullets">
              <li>Бой без удвоения ставки — всё считается по номиналу.</li>
              <li>Четыре семёрки на руке — пересдача; четыре восьмёрки — отмена всех комбинаций, кроме белы.</li>
              <li>Если все спасовали трижды, сдающий обязан сделать окончательную заявку.</li>
              <li>Капот, сделанный без контры, не заканчивает партию, даже если очков хватает.</li>
            </ul>
            <div className="rules-cta">
              <p>Готовы проверить себя за столом?</p>
              <Link className="btn" to="/register">Создать аккаунт</Link>
              <Link className="btn btn--ghost" to="/faq">Частые вопросы</Link>
            </div>
          </section>
        </article>
      </div>
    </>
  )
}
