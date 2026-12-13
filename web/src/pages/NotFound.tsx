import { Link } from 'react-router-dom'

export default function NotFound() {
  return (
    <section className="section page">
      <div className="container prose center">
        <p className="big-suit" aria-hidden="true">♠</p>
        <h1>Страница не найдена</h1>
        <p>Похоже, эта карта уже сыграна.</p>
        <Link className="btn" to="/">На главную</Link>
      </div>
    </section>
  )
}
