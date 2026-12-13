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

## Страницы сайта

| Адрес | Что там |
|-------|---------|
| `/` | главная: об игре, возможности, правила, скачать |
| `/privacy` | политика конфиденциальности (нужна для App Store и Google Play) — **черновик, проверить перед публикацией** |
| `/delete-account` | удаление аккаунта + форма заявки (нужна для Google Play) |

API:
- `GET /api/health` — проверка сервера и базы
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
   `DATABASE_URL = ${{Postgres.DATABASE_URL}}`
5. **Settings → Networking → Generate Domain** (или подключите свой домен).
6. Откройте `https://<домен>/api/health` — должно быть `{"db":"ok","status":"ok"}`.

## Что заменить перед запуском

- `web/src/config.ts` — почта поддержки и ссылки на App Store / Google Play (пока показывается «Скоро»).
- `web/src/pages/Privacy.tsx` — текст политики: дополнить данными компании, проверить юристом.
- Раздел «Правила» на главной — сверить с заказчиком формулировки по Базар Блоту.
