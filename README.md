# PracticeManager

Монорепозиторий с раздельными сервисами (без вложенности фронтов/бэкендов друг в друга).

## Структура

- `apps/student-api/` - backend студента (ASP.NET Core, PostgreSQL, EF Core)
- `apps/student-web/` - единый frontend-портал (студент + продакшн-кабинет сотрудника `/staff/*`)
- `apps/staff-api/` - backend преподавателя/учебной части (PracticeManager.Staff.Api)
- `templates/` - DOCX шаблоны
- `docs/` - ТЗ/документация

## Одна база данных

Оба backend-сервиса работают с одним внешним PostgreSQL на хосте (порт `5432`, база `practice_portal`).
Контейнер базы данных в Docker Compose не запускается; адрес и доступы задаются переменными
`POSTGRES_HOST`, `POSTGRES_PORT`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_DB` (см. `.env.example`).

- `staff-api` владеет схемой и миграциями (`Database:MigrateOnStartup=true`): при старте применяет все
  EF Core миграции и заполняет демо-данные.
- `student-api` запускается в режиме `Database:Mode=shared`: не применяет свои миграции, не создаёт
  таблицы и не выполняет свой демо-сид, а читает/пишет те же таблицы через отображение на snake_case.
  Он стартует после healthcheck `staff-api`, когда схема уже создана и засеяна.
- Файлы документов лежат в общем volume `storage`, поэтому версии, загруженные студентом,
  доступны преподавателю и наоборот.

Демо-студент портала - `00000000-0000-0000-0000-000000000071` (Иванов Максим Сергеевич),
тот же студент, которого видит staff-кабинет.

## Docker Compose (основной запуск)

Нужен запущенный PostgreSQL на хосте (порт `5432`). Параметры подключения задаются в `.env`
(см. `.env.example`). Контейнеры ходят на хост через `host.docker.internal`
(`extra_hosts: host-gateway`), поэтому PostgreSQL должен принимать подключения не только с
`127.0.0.1` (например, `listen_addresses = '*'`) и пускать пользователя из docker-подсети.

```bash
cp .env.example .env   # при необходимости укажи доступы к серверному PostgreSQL
docker compose up --build -d
```

При первом запуске `staff-api` сам применит все миграции и засеет демо-данные, после чего
поднимутся `student-api` и `portal-web`.

Сервисы по умолчанию:
- `portal-web` (единый frontend): http://localhost:35067 (студент), http://localhost:35067/staff (сотрудник)
- `student-api`: http://localhost:35068
- `staff-api`: http://localhost:35069
- PostgreSQL - внешний сервер на `POSTGRES_HOST:POSTGRES_PORT` (не контейнер Compose)

Демо-вход staff: `teacher@example.com / Teacher123!`, `admin@example.com / Admin123!`.

## Кабинет сотрудника

Единый портал (`/staff/*`) - продакшн-кабинет преподавателя и учебной части.
`STAFF_FRONTEND_API_MODE=http` (по умолчанию) проксирует запросы в `staff-api`
(`STAFF_BACKEND_URL`), который работает с общей PostgreSQL и общим файловым хранилищем.
Mock-режим удалён: все страницы и действия используют реальные данные и API.

## Проверка обмена данными

1. Открыть студента: http://localhost:35067/documents
2. Открыть кабинет преподавателя: http://localhost:35067/staff/login, войти `teacher@example.com / Teacher123!`.
3. Принять/вернуть документ студента в кабинете преподавателя.
4. Обновить страницу документов студента - статус, версия и комментарий совпадают.
5. Загрузить и отправить документ в кабинете студента.
6. Обновить «Рабочий стол» преподавателя - документ появился в «Документы на проверке».

## Полезные команды

```bash
docker compose config
docker compose ps
docker compose logs -f portal-web
docker compose logs -f student-api
docker compose logs -f staff-api
docker compose down
```
