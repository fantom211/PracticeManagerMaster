# Приёмка Staff API

## Актуализация 07.12.2026

Решение перенесено в Visual Studio-структуру с соседними C#-проектами в корне.
Добавлена миграция `20261207181257_TeachingIntegration`, применённая к существующей БД.
Новые контракты, их границы и примеры: `docs/integration/implementation-2026-12.md`.
Текущий прогон: 111 unit + 74 integration, 185 успешно; build: 0 предупреждений/ошибок.
В текущей среде локальный сервер PostgreSQL 18; PostgreSQL 16 остаётся целевым в Docker.
Нижеследующий подробный чек-лист относится к исходной приёмке ноября и не является
подтверждением полного сетевого тестирования с отдельным Student API.

## Условия проверки

- Рабочий каталог: `E:\hiu\ychet_praktick\asp`. Путь из задания
  `C:\Users\user\Documents\Проект по умолчанию\staff-backend` не использовался; расхождение
  зафиксировано также в `README.md` и `docs/decisions.md`.
- SDK: .NET 8.0.428 (`C:\Users\user\AppData\Local\Temp\opencode\dotnet8\dotnet.exe`).
- БД: локальный PostgreSQL 16-совместимый экземпляр, база `academytop`. Docker daemon в этой
  среде недоступен, поэтому интеграционные тесты запускались с `STAFF_TEST_FORCE_LOCAL=1`.
- Обозначения: **✅** — проверено командой/рантаймом; **🟡** — реализовано и подтверждено кодом
  или смежными тестами, но отдельный внешний сценарий не выполнялся; **⚪** — ограничение среды.

Сводные результаты:

| Проверка | Результат |
|---|---|
| `dotnet build PracticeManager.Staff.sln --no-restore -v minimal` | ✅ 0 предупреждений, 0 ошибок |
| `dotnet test PracticeManager.Staff.sln` (`STAFF_TEST_FORCE_LOCAL=1`) | ✅ 175 тестов: 111 unit + 64 integration, все пройдены |
| `C:\Users\user\AppData\Local\Temp\opencode\smoke.ps1` | ✅ `FAILURES=0` |
| `C:\Users\user\AppData\Local\Temp\opencode\errors.ps1` | ✅ `ERROR_PATH_FAILURES=0` |
| `docs/openapi.json` | ✅ OpenAPI 3.0.1, 71 path / 104 операции, схема `Bearer` |
| `/health`, `/ready`, `/swagger`, `/openapi.json` | ✅ `200` |
| Обязательная документация | ✅ `README.md`, `docs/{acceptance,decisions,frontend-contract,templates,integration/student-service}.md`, `docs/openapi.json` и 5 проектных skills в `.opencode/skills/` |

## 15.1. Сборка и запуск

| Пункт | Статус | Доказательство |
|---|---|---|
| `dotnet build` без предупреждений при `TreatWarningsAsErrors` | ✅ | `Directory.Build.props`; финальный вывод сборки: `Предупреждений: 0, Ошибок: 0` |
| `docker compose up -d db`: PostgreSQL 16 + healthcheck | 🟡 | `docker-compose.yml`: `postgres:16-alpine`, порт `5432`, healthcheck `pg_isready`. Сам запуск невозможен: Docker daemon недоступен |
| Миграции применяются к пустой БД | ✅ | `dotnet ef database update ... --connection ...staff_acceptance_empty --no-build` → `Done`; `dotnet ef migrations list` → `20261125212130_InitialCreate`; временная БД удалена |
| Seed выполняется один раз | 🟡 | `DemoDataSeeder.cs` возвращает управление, если `Users` не пусто; отдельного теста идемпотентности нет |
| API слушает `http://localhost:5081` | ✅ | `dotnet run --project PracticeManager.Staff.Api --no-launch-profile --urls http://localhost:5081`; smoke-скрипт проходит |
| `/swagger` показывает Bearer; `/openapi.json` валиден | ✅ | `/swagger` → `200` (редирект на `/swagger/index.html`); `docs/openapi.json` распарсен, `components.securitySchemes.Bearer` присутствует |
| `/health` → `200`, `/ready` → `200` с БД | ✅ | Прямые запросы: `200 ok` и `200 {"status":"ready"}`; тест `InfrastructureTests` |

## 15.2. Авторизация и роли

| Пункт | Статус | Доказательство |
|---|---|---|
| `admin@example.com` / `Admin123!` получает токен | ✅ | `AuthTests`; `smoke.ps1`: `admin login : 200` |
| `teacher@example.com` / `Teacher123!` видит только практики Иванова | ✅ | `AuthTests`, `TeacherScopeTests`; smoke: `practice detail owner : 200`, `scoped-out : 404` |
| Учитель получает `403` при создании практики/организации/договора | ✅ | `TeacherScopeTests`; `errors.ps1`: `403 teacher creates contract`; smoke: `teacher cannot import : 403` |
| Учитель получает `404` на чужого участника/документ | 🟡 | `PracticeService.ScopedParticipantAsync` (`PracticeService.cs:28-36`), `TeacherScopeTests` для практик и документов; отдельного GET-теста именно для чужого участника нет |
| Невалидный/просроченный JWT → `401` + `ProblemDetails` | ✅ | `AuthTests`; `errors.ps1`: `401 invalid token`, `401 expired token`, `401 problem content type` |
| Логин ограничивается после 10 попыток → `429` | ✅ | `WebApplicationExtensions.cs` (`PermitLimit = 10`); `errors.ps1`: `429 ... : True`, `Retry-After: 300`, `X-Trace-Id` |

## 15.3. Справочники и учебный план

| Пункт | Статус | Доказательство |
|---|---|---|
| CRUD для специальностей, групп, студентов, преподавателей, модулей, видов практик, типов документов и каталога практик | 🟡 | `ReferenceController.cs`, `ReferenceService.cs` (единый map сущностей); smoke проверяет все GET-справочники; мутационные сценарии покрыты кодом, не отдельными тестами |
| Удаление используемой сущности → `409` с русским сообщением | 🟡 | `ReferenceService.cs:83-105`; русские сообщения в `RussianValidatorsTests`; отдельного integration-теста удаления нет |
| `curriculum-import.xlsx` скачивается и открывается | ✅ | smoke: `curriculum template : 200`; `CurriculumTests` проверяет content-type и ZIP-сигнатуру; `ExcelServiceTests` открывает шаблон через `XLWorkbook` |
| Импорт примера даёт строки без ошибок | ✅ | `CurriculumTests`: `errors=0`, строк больше нуля; smoke: `admin import preview/confirm : 200` |
| Некорректная строка → `errors` по номеру строки и блокировка подтверждения | ✅ | `CurriculumTests`: `422`, ключ `row3`; `CurriculumService.cs:208-211` |
| Повторное подтверждение заменяет строки без дублей | 🟡 | `CurriculumService.cs:242-254`: сначала удаляет старые строки, затем добавляет подготовленные |
| Практика создаётся из строки плана и наследует поля | ✅ | `CurriculumTests`; `PracticeService.cs:81-102` |

## 15.4. Практики и участники

| Пункт | Статус | Доказательство |
|---|---|---|
| Практика `...0081` видна администратору и Иванову | ✅ | `DemoDataSeeder.cs`; `TeacherScopeTests`; smoke: `practice detail admin/owner : 200` |
| Список участников показывает организацию, руководителя, статус, прогресс и число документов | 🟡 | `PracticeService.cs:163-181`; smoke: `participants : 200` |
| Студенты другой группы → `422` | ✅ | `PracticeTests`; `errors.ps1`: `422 group mismatch`, полевые ошибки присутствуют |
| Дубли участников → `409` с id дублей | 🟡 | `PracticeTests`: `409`; `PracticeService.cs:196-198` формирует сообщение со списком id (отдельной проверки payload нет) |
| Завершение этапа пересчитывает `progressPercent` и `currentStage` | ✅ | `ProgressAndCompletenessTests.SetParticipantStage_RecalculatesProgressAndCompletesParticipant`: `75 → 100`, статус и `CurrentStageId` |
| `/practices/{id}/readiness` показывает отсутствующие организацию, договор и документы | 🟡 | `PracticeService.cs:436-464`; smoke: `readiness : 200` |

## 15.5. Документы и проверка

| Пункт | Статус | Доказательство |
|---|---|---|
| `GET /documents?participantId=...0071` — четыре документа с seed-статусами | 🟡 | `DemoDataSeeder.cs:217` задаёт `accepted/submitted/returned/notUploaded`; smoke проверяет список и документы участника |
| Принятие отправленного документа → `accepted`, строка проверки и уведомление | ✅ | `StatusTransitionTests`, `DocumentService.cs:126-149`; smoke: `document review accept : 200`, `document reviews : 200` |
| Возврат без комментария → `400`; с комментарием → `returned` | ✅ | `StatusTransitionTests`, `DocumentTests`; `errors.ps1`: `400 return without comment` |
| Проверка `notUploaded` → `409` | ✅ | `DocumentTests`, `StatusTransitionTests`; `errors.ps1`: `409 review notUploaded` |
| История версий неизменяема и скачивается | 🟡 | `DocumentService.cs:74-90`; smoke: `document version download : 200`; отдельного теста на неизменяемость нет |
| Completeness для Иванова: 1 принят, 1 на проверке, 1 возвращён, 1 отсутствует | 🟡 | `DemoDataSeeder.cs:217`; smoke: `document completeness : 200`; в `DocumentTests` проверен другой участник |

## 15.6. Организации и договоры

| Пункт | Статус | Доказательство |
|---|---|---|
| Неверный ИНН → `400` с полевой ошибкой | 🟡 | `OrganizationService.cs:118-129`; `RussianValidatorsTests`; отдельного integration-теста ответа нет |
| Договор `...0091`: два помещения, сгенерированный файл, связанная практика | 🟡 | `DemoDataSeeder.cs:172-194,365-461`; smoke: `contract detail`, `contract files`, `practice contracts : 200` |
| `/contracts/{id}/generate` создаёт DOCX | ✅ | `ContractTests` открывает результат как ZIP/OpenXML; smoke: `contract generate : 201` |
| DOCX открывается в Word и LibreOffice | 🟡 | Структура OpenXML проверена тестами; внешние офисные приложения в этой среде недоступны |
| 3 секции, средняя ландшафтная, без `{{` | ✅ | `ContractTests`: 3 `SectionProperties`, средняя `PageOrientationValues.Landscape`, `InnerText` без `{{`; `DocxRendererTests` также проверяет отсутствие токенов |
| Приложение 1: строка на практику и число студентов | 🟡 | `ContractService.cs:340-360`; expansion блоков проверен в `DocxEditorTests` |
| Приложение 2: строка на помещение | 🟡 | `ContractService.cs:362-366`; expansion блоков проверен в `DocxEditorTests` |
| Повторная генерация создаёт версию 2; версия 1 байт-идентична | ✅ | `ContractTests`: версии `1/2`, `firstBytesAgain == firstBytes` |
| Подписанный скан создаёт новую версию; `.docx` с расширением `.pdf` отклоняется | 🟡 | `ContractService.cs:263-279`; `UploadGuard.cs:9-21`; `errors.ps1`: `415 wrong magic bytes`; отдельного contract-сценария нет |
| Активация без сгенерированного файла → `422` | 🟡 | `ContractService.cs:144-149`; смежный тест `StatusTransitionTests` проверяет отсутствие связанной практики |

## 15.7. Задания и оценка

| Пункт | Статус | Доказательство |
|---|---|---|
| Групповое задание создаёт строку на каждого участника и обновляет их вместе | ✅ | `TaskTests`, `StatusTransitionTests` |
| Учитель проверяет только задания своих участников | ✅ | `TaskTests`: `404` для чужого участника; `TaskService.cs:24-30` |
| Два `PUT /participants/{id}/assessment` обновляют одну строку и аудируются | 🟡 | `AssessmentTests`: одна строка после повторного upsert; `AuditInterceptor.cs`; отдельной проверки обеих аудит-записей нет |
| `grade=2` + `result=passed` → `422` | ✅ | `AssessmentTests` |

## 15.8. Дашборд и отчёты

| Пункт | Статус | Доказательство |
|---|---|---|
| `/dashboard/summary` возвращает seed-числа: активных практик 1, студентов 5, завершивших 1, на проверке ≥1, отсутствующих ≥1 | ✅ | `DashboardTests` проверяет логику на контролируемых данных: 1 активная практика, 2 активных участника, 1 завершивший, 1 на проверке, 1 участник с отсутствующими документами; seed-состав задан в `DemoDataSeeder.cs`; smoke: `summary : 200` |
| Дашборд учителя ограничен практиками Иванова | 🟡 | `DashboardService.cs:22-28,81-91`; smoke: `dashboard/teacher : 200`; отдельного сравнения с чужими данными нет |
| Каждый отчёт возвращает JSON и XLSX с совпадающими числами | 🟡 | `ReportTests`; smoke проверяет 5 JSON + 5 XLSX; JSON и XLSX строятся из одного набора строк в `ReportService.cs:31-56` |
| XLSX: стилизованная шапка, автофильтр, замороженная шапка, даты `dd.MM.yyyy` | ✅ | `ExcelServiceTests.Export_WritesHeadersTypedValuesAutofilterAndFooter`: bold, `AutoFilter.IsEnabled`, диапазон, формат даты; `ExcelService.cs`: `FreezeRows(1)` |
| Экспорты учитывают область учителя | 🟡 | `ReportService.cs:31-56,78-84`; `ReportTests` проверяет JSON-scope; XLSX использует те же scoped-строки |

## 15.9. Качество

| Пункт | Статус | Доказательство |
|---|---|---|
| `dotnet test` проходит, включая интеграционные тесты | ✅ | 111 unit + 64 integration, `0` проваленных; интеграционные тесты используют `WebApplicationFactory` и Testcontainers с локальным fallback (`STAFF_TEST_FORCE_LOCAL=1`) |
| Нет секретов, реальных персональных данных и sample DOCX в коммите | 🟡 | `.gitignore` исключает `docs/source/*` кроме `README.md`, `storage/*`, `.env`, ключи; `docs/source/README.md` фиксирует политику; в конфигурации только development-заглушки. Рабочая папка не является Git-репозиторием, поэтому историю коммитов проверить нельзя |
| `docs/acceptance.md` содержит все пункты с доказательствами | ✅ | настоящий файл |
| Инструкция README работает на чистой машине | 🟡 | `README.md` содержит Restore/EF/run/test/tool-команды; чистая машина и Docker в этой среде недоступны; EF-команда проверена на временной БД |

## Известные ограничения среды

- Docker daemon недоступен: `docker compose up -d db` не выполнялся, но конфигурация сервиса и healthcheck присутствуют. Интеграционные тесты использовали локальный PostgreSQL через fallback.
- Word/LibreOffice не запускались: DOCX проверяется программно через OpenXML (включая число секций, ориентацию и отсутствие незаполненных токенов).
- Рабочая папка не является Git-репозиторием: утверждение «не коммитится» подтверждается правилами `.gitignore`, но не историей коммитов.
- Demo-база `academytop` использовалась повторно smoke/errors-скриптами; поэтому её текущие счётчики отличаются от первичного seed. Для проверки seed-чисел служит изолированный unit-тест и тестовая БД интеграционных тестов.
