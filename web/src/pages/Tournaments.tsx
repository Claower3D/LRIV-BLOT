import { Link } from 'react-router-dom'
import Chip3D from '../components/Chip3D'
import PageHero from '../components/PageHero'

const FORMATS = [
  { title: 'Вечерний кубок', when: 'Каждый день', text: '16 пар, игра до 151, выбывание после проигрыша. ', color: 'red' as const },
  { title: 'Турнир выходного дня', when: 'Суббота и воскресенье', text: '64 пары, сетка из шести раундов, финал до 301. Призовой фонд в фишках.', color: 'yellow' as const },
  { title: 'Клубная лига', when: 'Сезон — месяц', text: 'Партии в удобное время, очки за каждую победу. В конце сезона лучшие пары выходят в финал.', color: 'green' as const },
]

export default function Tournaments() {
  return (
    <>
      <PageHero title="Турниры" lead="Соревнования с сеткой, призами в фишках и записью в рейтинг. Первые турниры откроются вместе с выходом приложения." />
      <section className="section-tight">
        <div className="container">
          <div className="soon">
            <Chip3D color="yellow" size={80} stack={7} tilt={58} />
            <div>
              <h2>Скоро старт</h2>
              <p>Создайте аккаунт заранее — он понадобится для записи на турнир, а рейтинг начнёт копиться с первых партий.</p>
              <Link className="btn" to="/register">Создать аккаунт</Link>
            </div>
          </div>

          <h2 className="h2-section">Форматы</h2>
          <div className="formats">
            {FORMATS.map((f) => (
              <article key={f.title} className="format">
                <Chip3D color={f.color} size={46} stack={3} tilt={50} />
                <p className="format__when">{f.when}</p>
                <h3>{f.title}</h3>
                <p>{f.text}</p>
              </article>
            ))}
          </div>

          <h2 className="h2-section">Как устроен турнир</h2>
          <ol className="steps steps--wide">
            <li><b>Запись.</b> Записывайтесь в паре с другом или один — система подберёт партнёра.</li>
            <li><b>Взнос.</b> Вход в фишках, все взносы идут в призовой фонд.</li>
            <li><b>Сетка.</b> Пары встречаются по жребию, проигравшая выбывает.</li>
            <li><b>Награды.</b> Фишки и очки рейтинга получают все пары, дошедшие до четвертьфинала.</li>
          </ol>
          <p className="muted note">Форматы и призы могут измениться до запуска. Играют по <Link to="/rules">правилам LRIV BLOT</Link>.</p>
        </div>
      </section>
    </>
  )
}
