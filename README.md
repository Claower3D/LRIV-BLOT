# LRIV BLOT

Армянский Базар Блот: мобильная игра (Android + iOS), сайт проекта и общий Go-сервер.

```
lriv blot/
├── web/        сайт на React + Vite + TypeScript (только информация о проекте)
├── server/     Go-сервер: раздаёт сайт, API, база PostgreSQL (позже — игровой сервер)
├── design/     исходные картинки: баннер, главное меню, иконка приложения
├── docs/       DESIGN.md — стиль и план мобильного приложения
├── Dockerfile  сборка сайта + сервера в один образ (для Railway)
└── railway.json
```

## Быстрый локальный запуск (Windows)

Дважды щёлкните **`start-site.bat`**. Откроются два окна:
- **сервер** (`server/bin/lriv-server.exe`) — Go-сервер со встроенной базой PostgreSQL
  (при первом запуске скачает её, 1–2 минуты; данные лежат в `server/.localdb`);
- **сайт** — http://localhost:5173

Нужен только Node.js. Go и PostgreSQL ставить не надо. Локально включены тестовый вход по имени
и тестовая оплата (фишки начисляются без денег). Ключи Google/Apple — в `server/local.env`
(образец: `server/local.env.example`).

После изменения Go-кода пересоберите exe (нужен Go):
`cd server && go build -o bin/lriv-server.exe ./cmd/api`

## Страницы сайта

| Адрес | Что там |
|-------|---------|
| `/` | главная: об игре, возможности, правила, скачать |
| `/privacy` | политика конфиденциальности (нужна для App Store и Google Play) — **черновик, проверить перед публикацией** |
| `/delete-account` | удаление аккаунта + форма заявки (нужна для Google Play) |
| `/rules` | полные правила Базар Блота, оглавление, калькулятор раздачи |
| `/leaderboard`, `/tournaments`, `/faq`, `/support`, `/terms` | рейтинг, турниры, вопросы, поддержка, условия |
| `/register` | регистрация по почте и паролю (или Google / Apple) |
| `/login` | вход по почте и паролю, через Google, Apple (и тестовый вход локально) |
| `/forgot-password`, `/reset-password`, `/verify-email` | восстановление пароля и подтверждение почты |
| `/account` | профиль: имя, баланс фишек, история начислений |
| `/shop` | покупка фишек (цены в тенге, `server/internal/shop/packages.go`) |

API:
- `GET /api/health` — проверка сервера и базы
- `POST /api/auth/google` `{credential}`, `POST /api/auth/apple` `{idToken, firstName, lastName}` — вход;
  сервер проверяет ID-токен по ключам Google/Apple, ставит cookie и возвращает `token`
  (мобильное приложение шлёт его в заголовке `Authorization: Bearer ...`)
- `POST /api/auth/register` `{nickname, email, password, acceptTerms}`, `POST /api/auth/login` `{email, password}`
- `POST /api/auth/verify-email` `{token}`, `POST /api/auth/resend-verification`
- `POST /api/auth/forgot-password` `{email}`, `POST /api/auth/reset-password` `{token, password}`, `POST /api/me/password`
- `GET /api/leaderboard?by=rating|chips`, `POST /api/support`
- `GET /api/me`, `PATCH /api/me` `{nickname}`, `GET /api/me/chips/history`
- `GET /api/shop/packages`, `POST /api/shop/checkout` `{packageId}`
- `POST /api/account-deletion` — заявка на удаление `{ playerId, email, reason }` → таблица `account_deletion_requests`

## Локальный запуск

Нужны Node.js 20+ и Go 1.25+.

```bash
# 1. Сайт в режиме разработки (http://localhost:5173)
cd web
npm install
npm run dev

# 2. В другом терминале — Go-сервер (http://localhost:8080)
cd server
go run ./cmd/api
```

Без `DATABASE_URL` сервер тоже запустится, но форма удаления аккаунта вернёт «сервис недоступен».
С базой:

```bash
# Windows PowerShell
$env:DATABASE_URL="postgres://postgres:postgres@localhost:5432/lrivblot?sslmode=disable"
go run ./cmd/api
```

Таблицы создаются автоматически при старте (миграции в `server/internal/db/migrations`).

Проверить «боевую» сборку целиком:

```bash
cd web && npm run build
cd ../server && go run ./cmd/api     # откройте http://localhost:8080
```

## Деплой на Railway

1. Залейте проект на GitHub.
2. В Railway: **New Project → Deploy from GitHub repo** → выберите репозиторий.
   Railway найдёт `Dockerfile` и `railway.json` и соберёт сайт и сервер в один сервис.
3. В том же проекте: **New → Database → PostgreSQL**.
4. В сервисе приложения → **Variables** добавьте:
   `DATABASE_URL = ${{Postgres.DATABASE_URL}}`, `GOOGLE_CLIENT_IDS`, `APPLE_CLIENT_IDS`, `APPLE_REDIRECT_URI`,
   `PAYMENTS_MODE=off` (до подключения платёжки), `PUBLIC_URL=https://<домен>` и SMTP-переменные для писем. **Не** включайте `DEV_LOGIN` и `APP_ENV=dev` на Railway.
5. **Settings → Networking → Generate Domain** (или подключите свой домен).
6. Откройте `https://<домен>/api/health` — должно быть `{"db":"ok","status":"ok"}`.

## Что заменить перед запуском

- `web/src/config.ts` — почта поддержки и ссылки на App Store / Google Play (пока показывается «Скоро»).
- `web/src/pages/Privacy.tsx` — текст политики: дополнить данными компании, проверить юристом.
- Раздел «Правила» на главной — сверить с заказчиком формулировки по Базар Блоту.

## Безопасность аккаунтов

- Пароли — Argon2id (параметры OWASP), в базе только хеш.
- Ссылки из писем одноразовые, в базе хранится только их хеш; сброс пароля действует 1 час.
- Смена/сброс пароля закрывает все сессии.
- Ограничение попыток: 8 попыток входа на почту за 15 минут, лимиты на регистрацию и письма.
- Ответ «забыли пароль» одинаковый для любой почты — нельзя проверить, кто зарегистрирован.
