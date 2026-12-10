# Teacher Frontend (teacher-frontend)

Кабинет преподавателя для информационной системы управления практикой.
Визуальная оболочка модуля «Модуль преподавателя» из технического задания
(раздел 3.1.3), интегрированная с реальным backend **PracticeManager.Staff.Api**.

## Запуск

1. Запустите Staff API (см. `C:\dev\opencode\teacher\PracticeManager\README.md`):

```powershell
cd C:\dev\opencode\teacher\PracticeManager
docker compose up -d db
dotnet ef database update --project src/PracticeManager.Staff.Infrastructure --startup-project src/PracticeManager.Staff.Api
dotnet run --project src/PracticeManager.Staff.Api
```

API слушает `http://localhost:5081`.

2. Запустите фронтенд:

```bash
cd teacher-frontend
npm install
npm run dev
```

Приложение откроется на **http://localhost:3000** → редирект на страницу входа.

Демо-учётная запись: **teacher@example.com** / **Teacher123!**
(создаётся Staff API при первом запуске на пустой базе).

Переменная окружения `BACKEND_URL` (по умолчанию `http://localhost:5081`)
задаёт адрес Staff API для серверного прокси.

## Как устроена интеграция

- `next.config.ts` — редирект `/` → `/teacher/dashboard`.
- `src/app/api/[...path]/route.ts` — same-origin прокси к Staff API:
  - подставляет `Authorization: Bearer` из httpOnly-cookie `teacher_token`;
  - сохраняет токен после `POST /api/v1/auth/login`;
  - очищает cookie на `POST /api/v1/auth/logout`.
- `src/lib/api.ts` — клиент teacher API:
  - реальные вызовы `/api/v1/...` Staff API;
  - адаптеры backend-ответов в UI-модели (практики, студенты, документы, задания, комментарии, уведомления);
  - без mock-заглушек: все операции идут в общий Staff API.

Список недостающих endpoints и предложенные контракты — в
[`apiforback.md`](../apiforback.md) в корне репозитория.

## Структура

```text
src/app/
  login/             — вход (email/пароль Staff API)
  api/[...path]/     — прокси к Staff API с JWT-cookie
  teacher/
    dashboard/       — рабочий стол преподавателя
    practices/       — назначенные практики, студенты, карточка студента
    documents/       — документы на проверке и карточка документа
    assignments/     — задания преподавателя
    notifications/   — уведомления преподавателя
    progress/        — академический прогресс
    profile/         — профиль преподавателя

src/lib/
  api.ts             — teacher API-клиент и адаптеры
  types.ts           — UI-модели
```

## Команды

```bash
npm run dev     # разработка
npm run build   # production build
npm run lint    # ESLint
```

> Если `teacher-frontend/node_modules` — junction на `../frontend/node_modules`,
> production build запускайте через `next build --webpack`: Turbopack требует
> собственный `node_modules` внутри корня проекта.
