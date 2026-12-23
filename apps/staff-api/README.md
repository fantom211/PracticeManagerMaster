# Staff API — учебная часть практики

Backend-only сервис учебной части на ASP.NET Core 8. Сервис использует общую с другими подсистемами базу PostgreSQL `academytop`, но владеет своей схемой и миграциями. Фронтенда, PDF, почты, push-уведомлений и личного кабинета организаций в этом репозитории нет.

Фактический рабочий каталог: `E:\hiu\ychet_praktick\asp`. В задании был указан другой путь (`C:\Users\user\Documents\Проект по умолчанию\staff-backend`); расхождение зафиксировано в итоговом отчёте.

## Состав

Структура Visual Studio: файл решения и папки C#-проектов расположены рядом в корне,
без промежуточных `src`, `tests`, `tools`. Веб-проект для запуска: `PracticeManager.Staff.Api`.
Доработки по трём описаниям API: [контракт интеграции](docs/integration/implementation-2026-12.md).

| Проект | Назначение |
|---|---|
| `PracticeManager.Staff.Domain` | Сущности, перечисления, доменные правила |
| `PracticeManager.Staff.Application` | DTO, абстракции, сервисы, авторизация и бизнес-правила |
| `PracticeManager.Staff.Infrastructure` | EF Core/Npgsql, миграции, файловое хранилище, DOCX/XLSX, аудит |
| `PracticeManager.Staff.Api` | controllers, JWT, OpenAPI, health/readiness, composition root |
| `PracticeManager.Staff.Tools` | Генерация и проверка DOCX-шаблонов, XLSX-шаблона импорта |
| `PracticeManager.Staff.UnitTests` | xUnit-тесты бизнес-правил, документов, таблиц и хранилища |
| `PracticeManager.Staff.IntegrationTests` | WebApplicationFactory + Testcontainers с локальным fallback |

## Требования

- .NET SDK 8.0.x (проверено на 8.0.428). Более новые SDK сами по себе не гарантируют targeting pack `net8.0`.
- PostgreSQL 16. Локальный экземпляр в Development-конфигурации: `localhost:5432`, `postgres/postgres`, база `academytop`.
- Docker — только для Testcontainers. Если daemon недоступен, интеграционные тесты автоматически создают временную базу в локальном PostgreSQL.

Поднять базу через Docker:

```powershell
docker compose up -d db
```

## Запуск

Запуск контейнеров, переменные и сохранение данных: [Docker](docs/docker.md).

Команды выполняются из каталога с `PracticeManager.Staff.sln`. Нужен ASP.NET Core Runtime 8
(он входит в .NET 8 SDK), одного .NET Runtime без ASP.NET недостаточно.

```powershell
dotnet tool restore
$env:ASPNETCORE_ENVIRONMENT='Development'
dotnet ef database update --project PracticeManager.Staff.Infrastructure --startup-project PracticeManager.Staff.Api
dotnet run --project PracticeManager.Staff.Api
```

API слушает `http://localhost:5081`:

- Swagger UI: `http://localhost:5081/swagger`
- OpenAPI JSON: `http://localhost:5081/openapi.json`
- Проверки: `GET /health`, `GET /ready`

Демо-пользователи создаются при первом запуске на пустой базе:

| Email | Пароль | Роль |
|---|---|---|
| `admin@example.com` | `Admin123!` | `admin` (учебная часть) |
| `teacher@example.com` | `Teacher123!` | `teacher` |
| `smirnova@example.com` | `Teacher123!` | `teacher` |

Для работы не с демо-данными задайте свои значения через переменные окружения (например, `ConnectionStrings__Default`, `Jwt__Key`) и отключите Development-профиль. Секреты в репозитории — только development-заглушки.

## Конфигурация

| Ключ | Назначение |
|---|---|
| `ConnectionStrings:Default` | Строка подключения к `academytop` |
| `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:LifetimeHours` | Параметры JWT; ключ не короче 32 символов |
| `Storage:Root` | Каталог файлов (`contracts`, `documents`, `imports`, `tmp`) |
| `Templates:Root` | Каталог DOCX-шаблонов |
| `Cors:AllowedOrigins` | Разрешённые источники CORS |

Относительные пути `Storage:Root` и `Templates:Root` раскрываются относительно content root API-проекта.

## Тесты

```powershell
dotnet test PracticeManager.Staff.sln
```

Переменные для принудительного локального fallback при отсутствии Docker:

```powershell
$env:STAFF_TEST_FORCE_LOCAL='1'
$env:STAFF_TEST_DB_HOST='localhost'
$env:STAFF_TEST_DB_PORT='5432'
$env:STAFF_TEST_DB_USER='postgres'
$env:STAFF_TEST_DB_PASSWORD='postgres'
```

Интеграционные тесты создают отдельную базу и удаляют её после завершения; демо-база `academytop` не изменяется.

## Инструменты шаблонов

```powershell
dotnet run --project PracticeManager.Staff.Tools -- normalize-templates
dotnet run --project PracticeManager.Staff.Tools -- verify
dotnet run --project PracticeManager.Staff.Tools -- curriculum-template
```

`docs/source/*.docx` — локальные исходники, которые не коммитятся; в репозитории остаётся только `docs/source/README.md`.

## Документация

- `docs/decisions.md` — архитектурные решения.
- `docs/frontend-contract.md` — контракт для фронтенда.
- `docs/integration/student-service.md` — интеграция со сервисом студентов.
- `docs/templates.md` — шаблоны и правила генерации документов.
- `docs/api-examples.md` — примеры запросов.
- `docs/acceptance.md` — результаты проверки приёмки и ограничения.
- `docs/openapi.json` — сгенерированная спецификация OpenAPI 3.
