import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import PageHero from '../components/PageHero'
import ScoreCalculator from '../components/ScoreCalculator'
import { CARD_VALUES, FOURS, MULTIPLIERS, ORDER_PLAIN, ORDER_TRUMP, SEQUENCES, TARGET } from '../lib/blot'

const SECTIONS = [
  { id: 'basics', title: 'Коротко об игре' },
  { id: 'cards', title: 'Карты и их сила' },
  { id: 'deal', title: 'Раздача' },
  { id: 'bazar', title: 'Базар' },
  { id: 'play', title: 'Розыгрыш' },
  { id: 'combos', title: 'Бонусные комбинации' },
  { id: 'scoring', title: 'Подсчёт очков' },
  { id: 'calculator', title: 'Калькулятор раздачи' },
  { id: 'match', title: 'Конец партии' },
  { id: 'glossary', title: 'Основные термины' },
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
        lead="Полные правила, по которым играют за столами LRIV BLOT: раздача, базар, капут и кананч, розыгрыш, бонусы и подсчёт очков."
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
          {/* ---------- Цель игры ---------- */}
          <section id="basics" className="rule-sec">
            <h2>Коротко об игре</h2>
            <div className="facts">
              <div><b>4</b><span>игрока</span></div>
              <div><b>2</b><span>команды, партнёры напротив</span></div>
              <div><b>32</b><span>карты, от семёрки до туза</span></div>
              <div><b>{TARGET}</b><span>очков — цель партии</span></div>
            </div>
            <p>
              Играют четверо, две команды по двое, партнёры сидят друг напротив друга. Игра идёт из нескольких
              раундов, в конце каждого очки команд суммируются. Побеждает команда, которая первой наберёт <b>{TARGET} очков</b>.
            </p>
            <p>
              Перед каждым раундом идёт <b>базар</b> — торговля за право выбрать козырь. Команда, взявшая базар,
              обязана выполнить свою заявку, иначе очки уходят соперникам.
            </p>
          </section>

          {/* ---------- Карты ---------- */}
          <section id="cards" className="rule-sec">
            <h2>Карты и их сила</h2>
            <p>Колода из 32 карт — от 7 до туза каждой из четырёх мастей (♠ ♥ ♦ ♣). Сила и стоимость карты зависят от контракта.</p>

            <h3>Старшинство в козыре (и в каждой масти при «всех козырях»)</h3>
            <MiniCards cards={ORDER_TRUMP} suit="♣" ranked />
            <p className="muted">Валет и девятка поднимаются на самый верх: козырной валет бьёт любую карту.</p>

            <h3>Старшинство в остальных мастях и в бое</h3>
            <MiniCards cards={ORDER_PLAIN} suit="♥" ranked />

            <h3>Стоимость карт</h3>
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr><th>Карта</th><th>Козырь</th><th>Не козырь</th><th>Бой</th><th>Все козыря</th></tr>
                </thead>
                <tbody>
                  {CARD_VALUES.map((c) => (
                    <tr key={c.rank}>
                      <td>{c.name}</td>
                      <td className={c.trump >= 14 ? 'hl' : ''}>{c.trump}</td>
                      <td>{c.plain}</td>
                      <td className={c.boy === 19 ? 'hl' : ''}>{c.boy}</td>
                      <td className={c.all >= 15 ? 'hl' : ''}>{c.all}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="callout">
              <b>С козырем и в бое — 152 очка + 10 за последнюю взятку</b>, всего 162, то есть 16 «саев».
              <br /><b>Все козыря — 252 очка + 10 за последнюю взятку</b>, всего 262, то есть 26 саев.
            </div>
          </section>

          {/* ---------- Раздача ---------- */}
          <section id="deal" className="rule-sec">
            <h2>Раздача</h2>
            <ol className="steps">
              <li>Ещё до базара каждому игроку раздают по <b>8 карт</b>. Прикупа нет.</li>
              <li>Сдача переходит по кругу к следующему игроку.</li>
              <li>Первым говорит в базаре и первым ходит игрок <b>слева от сдающего</b>.</li>
              <li>Если у кого-то на руке <b>четыре семёрки</b>, он объявляет об этом, и карты пересдаёт следующий игрок.</li>
            </ol>
          </section>

          {/* ---------- Базар ---------- */}
          <section id="bazar" className="rule-sec">
            <h2>Базар</h2>
            <p>
              После раздачи игроки по очереди либо делают заявку, либо пасуют. Заявка имеет вид «X мастей»,
              где X — число от 8, а масть — черви, крести, бубны, пики, <b>бой</b> (без козыря) или <b>все козыря</b>.
              Заявка значит: <b>наша команда наберёт не меньше X × 10 очков</b>. Например, «10 червей» —
              черви козырь, цель — 100 очков.
            </p>
            <ul className="bullets">
              <li>Каждая следующая заявка — с большим числом.</li>
              <li>
                <b>Капут</b> — обязательство взять все 8 взяток. После заявки на капут любая следующая заявка должна быть
                тоже капутом с большим числом либо кананчом.
              </li>
              <li>
                <b>Кананч</b> — обязательство взять все 8 взяток <b>в одного</b>. Его можно объявить <b>вне очереди</b>.
                После кананча любая следующая заявка — только кананч с большим числом.
              </li>
              <li>
                Соперники могут объявить <b>контру</b>. После контры базар останавливается: заявки больше не принимаются,
                и только команда, взявшая базар, может ответить <b>реконтрой</b>.
              </li>
              <li>Базар заканчивается после <b>4 пасов подряд</b>. Самая высокая заявка становится контрактом.</li>
              <li>Если заявок не было и все четверо спасовали — пересдача.</li>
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
              <p className="is-result">Контракт: 10 червей у команды Юг–Север, с контрой (ставка ×2)</p>
            </div>

            <h3>Множители контры и реконтры</h3>
            <div className="table-wrap">
              <table className="data-table data-table--narrow">
                <thead><tr><th>Контракт</th><th>Без контры</th><th>Контра</th><th>Реконтра</th></tr></thead>
                <tbody>
                  <tr><td>С козырем, все козыря</td><td>×{MULTIPLIERS.none}</td><td>×{MULTIPLIERS.kontra}</td><td>×{MULTIPLIERS.rekontra}</td></tr>
                  <tr><td>Бой</td><td>×{MULTIPLIERS.none}</td><td>×{MULTIPLIERS.kontra}</td><td>×{MULTIPLIERS.rekontra}</td></tr>
                </tbody>
              </table>
            </div>
          </section>

          {/* ---------- Ход игры ---------- */}
          <section id="play" className="rule-sec">
            <h2>Ход игры</h2>
            <p>
              Игрок слева от сдающего делает первый ход. В раунде 8 взяток — по одной карте от каждого игрока.
              Взятку забирает старшая карта масти хода или, если били козырем, старший козырь. Забравший ведёт следующий круг.
            </p>
            <div className="obligations">
              <div>
                <h4>Есть карта нужной масти</h4>
                <p>Кладёте её — не обязательно старшую.</p>
              </div>
              <div>
                <h4>Нет нужной масти</h4>
                <p>Обязательно бросаете козырь (перекозыряете), по возможности старше уже сброшенных.</p>
              </div>
              <div>
                <h4>Старшая карта у партнёра</h4>
                <p>Если карта партнёра уже старшая на столе, перекозырять не обязательно — можно положить любую карту.</p>
              </div>
              <div>
                <h4>Нет ни масти, ни козыря</h4>
                <p>Можно положить любую карту.</p>
              </div>
            </div>
            <p className="muted">
              В бое козыря нет: без нужной масти кладите любую карту. При «всех козырях» каждая масть играет как козырная,
              а без нужной масти тоже можно положить любую карту.
            </p>
          </section>

          {/* ---------- Бонусы ---------- */}
          <section id="combos" className="rule-sec">
            <h2>Бонусные комбинации</h2>
            <p>Некоторые наборы карт дают дополнительные очки. Последовательности идут в порядке 7, 8, 9, 10, В, Д, К, Т.</p>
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
                <div>
                  <b>Блот-Реблот</b> — 20 очков<br />
                  <span className="muted">Король и дама козыря у одного игрока. Объявляется, когда обе карты пары сыграны, и засчитывается всегда.</span>
                </div>
              </div>
            </div>

            <h3>Четвёрки — четыре одинаковые карты</h3>
            <div className="table-wrap">
              <table className="data-table">
                <thead><tr><th>Карты</th><th>С козырем</th><th>Бой</th><th>Все козыря</th></tr></thead>
                <tbody>
                  {FOURS.map((f) => (
                    <tr key={f.rank}>
                      <td>{f.name}</td>
                      <td className={f.trump >= 140 ? 'hl' : ''}>{f.trump}</td>
                      <td className={f.boy >= 190 ? 'hl' : ''}>{f.boy}</td>
                      <td className={f.all >= 150 ? 'hl' : ''}>{f.all}</td>
                    </tr>
                  ))}
                  <tr><td>Четыре восьмёрки</td><td colSpan={3}>стирают комбинации команды соперников, кроме четвёрок</td></tr>
                  <tr><td>Четыре семёрки</td><td colSpan={3}>перед началом игры объявляются — пересдаёт следующий игрок</td></tr>
                </tbody>
              </table>
            </div>
            <ul className="bullets">
              <li>Когда обе команды объявили четвёрку, побеждает старшая: <b>с козырем и все козыря — В &gt; 9 &gt; Т &gt; 10 &gt; К &gt; Д</b>, <b>в бое — Т &gt; 10 &gt; К &gt; Д &gt; В</b>.</li>
              <li>Любая четвёрка сильнее комбинации «100», даже когда обе стоят 100 очков.</li>
            </ul>

            <h3>Как объявлять</h3>
            <p>
              Игрок заявляет бонус перед первым ходом (говорит, что у него есть: терц, 50, 100, четвёрка),
              а показывает перед вторым ходом. Если игрок забыл показать, соперник может на следующем ходе показать свой —
              даже более слабый — бонус и вытеснить его.
            </p>

            <h3>Приоритет комбинаций</h3>
            <p>
              Бонусы могут быть у обеих команд, но в борьбе участвуют только самые сильные бонусы каждой команды.
              Все заявленные бонусы победившей команды засчитываются, проигравшей — нет.
            </p>
            <ol className="steps">
              <li><b>Выше очки</b> — засчитывается комбинация с большей ценностью.</li>
              <li><b>Выше «бой»</b> — при равной ценности выигрывает комбинация со старшей верхней картой.</li>
              <li><b>Козырная масть</b> — при полностью равных параметрах козырная комбинация побеждает.</li>
              <li>Если и тут равно — побеждает первый игрок с комбинацией, начиная от игрока слева от сдающего.</li>
            </ol>
            <p className="muted">Блот-Реблот всегда засчитывается, вне этих правил.</p>
          </section>

          {/* ---------- Подсчёт ---------- */}
          <section id="scoring" className="rule-sec">
            <h2>Подсчёт очков</h2>
            <p>
              По итогам раунда очки взяток суммируются и делятся на 10 — получаются <b>саи</b>. К ним прибавляются бонусы
              каждой команды. Контракт выполнен, если команда, взявшая базар, набрала с бонусами не меньше заявки × 10.
              <b> База</b> — 16 саев (при «всех козырях» — 26).
            </p>
            <div className="score-cases">
              <div className="score-case">
                <h4>Выполнен без контры</h4>
                <p>Взявшие базар: <b>заявка × множитель + 16 − саи соперника + свои бонусы</b>.</p>
                <p>Соперники: взятые саи + свои бонусы.</p>
              </div>
              <div className="score-case">
                <h4>Выполнен с контрой или реконтрой</h4>
                <p>Взявшие базар: <b>заявка × множитель + 16 + все бонусы обеих команд</b>.</p>
                <p>Соперники: 0.</p>
              </div>
              <div className="score-case score-case--bad">
                <h4>Контракт провален</h4>
                <p>Взявшие базар: 0.</p>
                <p>Соперники: <b>заявка × множитель + 16 + все бонусы обеих команд</b> (их взятые саи не учитываются).</p>
              </div>
            </div>

            <h3>Капут, кананч и обратный капут</h3>
            <div className="table-wrap">
              <table className="data-table">
                <thead><tr><th></th><th>С козырем и бой</th><th>Все козыря</th></tr></thead>
                <tbody>
                  <tr><td>Обычная раздача</td><td>16</td><td>26</td></tr>
                  <tr><td>Капут — все 8 взяток у команды</td><td className="hl">25 (+90 очков)</td><td className="hl">35 (+90 очков)</td></tr>
                  <tr><td>Кананч — все 8 взяток у одного</td><td className="hl">35 (+190 очков)</td><td className="hl">45 (+190 очков)</td></tr>
                </tbody>
              </table>
            </div>
            <p className="muted">В таблице — база, которая используется в формулах вместо 16 (или 26).</p>
            <div className="score-cases">
              <div className="score-case score-case--bad">
                <h4>Обратный капут («тарс капут»)</h4>
                <p>Команда, взявшая базар, не взяла ни одной взятки — она <b>сразу проигрывает весь матч</b>, независимо от счёта.</p>
              </div>
              <div className="score-case score-case--gold">
                <h4>Капут с контрой</h4>
                <p>Матч не заканчивается капутом или кананчом — кроме случая, когда <b>капут был объявлен с контрой и успешно выполнен</b>.</p>
              </div>
            </div>

            <h3>Пример</h3>
            <div className="example">
              <p>Контракт — <b>10 червей</b>. Юг–Север взяли 98 очков и показали терц (20). Восток–Запад взяли 64.</p>
              <ol>
                <li>Проверка: 98 + 20 = 118 ≥ 100 — контракт выполнен.</li>
                <li>Саи соперников: 64 → 6.</li>
                <li>Юг–Север: 10 × 1 + 16 − 6 + 2 = <b>22</b>. Восток–Запад: <b>6</b>.</li>
              </ol>
              <p>Если бы Юг–Север взяли только 72 без бонусов — контракт провален: Восток–Запад записали бы 10 + 16 = <b>26</b>.</p>
            </div>
          </section>

          {/* ---------- Калькулятор ---------- */}
          <section id="calculator" className="rule-sec">
            <h2>Калькулятор раздачи</h2>
            <p>Введите итоги раздачи — калькулятор посчитает очки по правилам LRIV BLOT и покажет, откуда взялась каждая цифра.</p>
            <ScoreCalculator />
          </section>

          {/* ---------- Победа ---------- */}
          <section id="match" className="rule-sec">
            <h2>Победа</h2>
            <ul className="bullets">
              <li>Игра заканчивается, как только одна из команд достигает целевой суммы — <b>{TARGET} очков</b>.</li>
              <li>Исключение — <b>обратный капут</b>: матч завершается немедленно, и команда, допустившая его, проигрывает.</li>
              <li>Капут или кананч матч не заканчивают — кроме капута, объявленного с контрой и успешно выполненного.</li>
            </ul>
          </section>

          {/* ---------- Термины ---------- */}
          <section id="glossary" className="rule-sec">
            <h2>Основные термины</h2>
            <dl className="glossary">
              <dt>Взятка</dt><dd>4 карты одного круга — по одной от каждого игрока. В раунде 8 взяток.</dd>
              <dt>Козырь</dt><dd>Масть, объявленная командой, взявшей базар. Любой козырь бьёт любую не-козырную карту.</dd>
              <dt>Бой</dt><dd>Контракт без козыря — ни одна масть не имеет преимущества.</dd>
              <dt>Все козыря</dt><dd>Каждая масть играет как козырная. В раздаче 252 очка + 10 за последнюю взятку.</dd>
              <dt>Перекозырять</dt><dd>Бросить козырь, когда нет масти хода.</dd>
              <dt>Блот-Реблот</dt><dd>Король и дама козыря в одной руке. Даёт +20 очков.</dd>
              <dt>Капут</dt><dd>Забрать все 8 взяток — одним игроком либо двумя. Крупный бонус.</dd>
              <dt>Кананч</dt><dd>Забрать все 8 взяток одним игроком. При базаре заказывается в первую очередь.</dd>
              <dt>Контра</dt><dd>Оспорить контракт соперника — стоимость увеличивается.</dd>
              <dt>Реконтра</dt><dd>Ответ на контру — стоимость возрастает ещё сильнее.</dd>
              <dt>Последняя взятка</dt><dd>Команда, забравшая последнюю взятку, получает дополнительно +10 очков.</dd>
              <dt>Саи</dt><dd>Очки взяток, делённые на 10.</dd>
            </dl>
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
