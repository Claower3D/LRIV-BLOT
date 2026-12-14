# LRIV BLOT — приложение (Unity)

Unity **6.7 LTS**, Android + iOS, альбомная ориентация.
Приложение работает с тем же Go-сервером и той же базой, что и сайт
(протокол игры — `docs/PROTOCOL.md` в корне репозитория).

## Как открыть

1. Unity Hub → **Add → Add project from disk** → папка `unity/LRIV-BLOT`.
2. Выберите редактор **6.7 LTS** (с модулями Android Build Support и iOS Build Support).
3. При первом открытии проект сам создаст сцену `Assets/Scenes/Main.unity` и настроит
   сборку (меню **LRIV BLOT → Настроить проект** — повторить вручную).
4. Нажмите **Play** — откроется заставка, меню и стол.

Весь интерфейс собирается кодом (`Assets/LrivBlot/Scripts`), сцену руками собирать не нужно.

## Сервер

По умолчанию — `https://lriv-blot-production.up.railway.app`.
Для локального сервера: **Настройки → Сервер игры** → `http://localhost:8080`
(в редакторе) или `http://<IP компьютера>:8080` (с телефона в той же Wi-Fi сети,
только Development-сборка).

## Сборка на Android

File → Build Profiles → Android → Switch Platform → Build (APK) или Build And Run
(телефон по USB с включённой отладкой). Для Google Play нужен AAB и ключ подписи.

## Структура

| Папка | Что там |
|---|---|
| `Scripts/App.cs` | точка входа, Canvas, переходы между экранами |
| `Scripts/Theme.cs` | цвета, шрифты; карты, масти, фишки и стол рисуются кодом |
| `Scripts/UI.cs` | конструктор интерфейса |
| `Scripts/Screens` | заставка, меню (по макету), вход, настройки |
| `Scripts/Table` | игровой стол, карты, анимации |
| `Scripts/Net` | REST (вход) и WebSocket (игра) |
| `Editor/ProjectSetup.cs` | настройка сцены и сборки |
