import { Link } from 'react-router-dom'
import PageHero from '../components/PageHero'
import { SITE } from '../config'

const GROUPS: { title: string; items: { q: string; a: React.ReactNode }[] }[] = [
  {
    title: 'Игра',
    items: [
      { q: 'Где скачать LRIV BLOT?', a: <>Приложение готовится к выходу в App Store и Google Play. Создайте аккаунт уже сейчас — он будет работать и в приложении.</> },
      { q: 'По каким правилам идёт игра?', a: <>По правилам LRIV BLOT: базар с 8, бой и все козыря, контра и реконтра, капут и кананч, игра до 355 очков. Всё подробно — на странице <Link to="/rules">правил</Link>.</> },
      { q: 'Можно ли играть с другом против других?', a: 'Да. Пригласите друга за стол — вы будете партнёрами, а соперников подберёт система.' },
      { q: 'Что будет, если пропадёт интернет?', a: 'Вы вернётесь за свой стол и продолжите с того же хода. Пока вас нет, за вас ходит бот, чтобы партнёр не ждал.' },
    ],
  },
  {
    title: 'Аккаунт',
    items: [
      { q: 'Как зарегистрироваться?', a: <>По почте и паролю или в одно касание через Google или Apple — на странице <Link to="/register">регистрации</Link>.</> },
      { q: 'Забыл пароль. Что делать?', a: <>Откройте <Link to="/forgot-password">восстановление пароля</Link> и введите почту — пришлём ссылку. Она действует час.</> },
      { q: 'Можно поменять имя в игре?', a: <>Да, в <Link to="/account">профиле</Link> — кнопка «Изменить имя».</> },
      { q: 'Как удалить аккаунт?', a: <>Инструкция и форма — на странице <Link to="/delete-account">удаления аккаунта</Link>.</> },
    ],
  },
  {
    title: 'Фишки',
    items: [
      { q: 'Зачем нужны фишки?', a: 'Фишки — ставка за столом и вход в турниры. Новым игрокам мы дарим стартовый запас.' },
      { q: 'Можно вывести фишки или обменять на деньги?', a: 'Нет. Фишки — только игровая валюта: их нельзя вывести, продать или обменять на деньги.' },
      { q: 'Купил фишки, а они не пришли', a: <>Обычно начисление мгновенное. Если прошло больше 15 минут — напишите в <Link to="/support">поддержку</Link>, указав почту аккаунта и время покупки.</> },
    ],
  },
]

export default function Faq() {
  return (
    <>
      <PageHero title="Частые вопросы" lead="Коротко о самом важном. Не нашли ответа — поддержка на связи." />
      <section className="section-tight">
        <div className="container faq">
          {GROUPS.map((g) => (
            <div key={g.title} className="faq__group">
              <h2>{g.title}</h2>
              {g.items.map((it) => (
                <details key={it.q} className="faq__item">
                  <summary>{it.q}</summary>
                  <div className="faq__a">{it.a}</div>
                </details>
              ))}
            </div>
          ))}
          <div className="faq__more">
            <p>Остались вопросы?</p>
            <Link className="btn" to="/support">Написать в поддержку</Link>
            <a className="btn btn--ghost" href={`mailto:${SITE.supportEmail}`}>{SITE.supportEmail}</a>
          </div>
        </div>
      </section>
    </>
  )
}
