# Интеграция со студенческим сервисом

## Реализация в Docker (09.12.2026)

Оба backend работают с одним PostgreSQL `practice_portal`. `staff-api` применяет миграции и
заполняет демо-данные; `student-api` запускается с `Database__Mode=shared`, не применяет свои
миграции/сид и отображает модель на snake_case-таблицы staff. Демо-студент портала —
`00000000-0000-0000-0000-000000000071`. Файлы версий документов лежат в общем volume `storage`.

Обновление 07.12.2026: [новые контракты и режим отдельных БД](implementation-2026-12.md).
Ниже сохранён исходный контракт общей БД; для сетевого режима Student используйте
описанный отдельно приём событий и согласованные UUID, не прямой доступ к чужим файлам.

Документ фиксирует контракт совместной работы двух сервисов с одной базой `practice_portal`
(schema `public`, PostgreSQL 16). Staff-сервис — единственный владелец схемы и миграций.
Студенческий сервис не создаёт, не переименовывает и не удаляет таблицы. Источник истины по
схеме — `PracticeManager.Staff.Infrastructure/Data/Migrations/20261125212130_InitialCreate.cs`
и модель `AppDbContextModelSnapshot.cs`. HTTP-контракт описан в `docs/frontend-contract.md`.

## 1. Владение таблицами и правила записи

| Таблица | Владелец | Пишет staff | Пишет студенческий сервис |
|---|---|---|---|
| `users` | staff | да | нет |
| `specialties`, `student_groups`, `students`, `teachers` | staff | да | чтение |
| `professional_modules`, `practice_catalog`, `curriculum_plans`, `curriculum_practices` | staff | да | нет |
| `practice_types`, `document_types` | staff | да | чтение |
| `practices`, `practice_stages` | staff | да | чтение |
| `practice_participants`, `participant_stages` | staff | да | чтение |
| `organizations`, `contracts`, `contract_premises`, `contract_files`, `practice_contracts` | staff | да | чтение организаций |
| `document_templates` | staff | да | чтение |
| `documents` | общая | статус, текущая версия, результат проверки | содержимое, новые версии, отправка на проверку |
| `document_versions` | общая | исправленная версия, комментарий проверки | загрузка/генерация версии |
| `document_reviews` | staff | да | нет |
| `tasks` | staff | создание, проверка | переходы статуса |
| `assessments` | staff | да | чтение |
| `diary_entries` | студенческий сервис | чтение | да |
| `notifications` | общая | вставка событий | отметка прочитанным |
| `audit_logs` | staff | да | нет |
| `college_settings`, `counters` | staff | да | чтение |
| `practice_type_document_requirements` | staff | да | чтение |

## 2. Канонический список таблиц и колонок

Обозначения: `!` — `NOT NULL`, `?` — nullable. Тип `timestamp with time zone` соответствует
`DateTimeOffset`, `date` — `DateOnly`, `jsonb` — строка с JSON, `uuid` — `Guid`.

|Таблица|Колонки (`name:type`, `?` nullable, `!` required)|
|---|---|
|college_settings|`id:uuid!`, `full_name:text!`, `short_name:text!`, `legal_address:text!`, `actual_address:text!`, `phone:text!`, `email:text!`, `director_position:text!`, `director_position_genitive:text!`, `director_full_name:text!`, `director_name_genitive:text!`, `director_short_name:text!`, `director_authority:text!`, `director_acting_form:text!`, `city:text!`, `program_level:text!`, `program_kind:text!`, `updated_at:timestamp with time zone!`|
|counters|`id:uuid!`, `scope:text!`, `year:integer!`, `value:integer!`|
|document_types|`id:uuid!`, `code:text!`, `name:text!`, `description:text?`|
|organizations|`id:uuid!`, `name:text!`, `inn:text?`, `ogrn:text?`, `legal_address:text?`, `actual_address:text?`, `phone:text?`, `email:text?`, `contact_person:text?`, `full_name:text?`, `short_name:text?`, `legal_form:text?`, `legal_form_genitive:text?`, `director_position:text?`, `director_position_genitive:text?`, `director_full_name:text?`, `director_name_genitive:text?`, `director_short_name:text?`, `director_authority:text?`, `director_acting_form:text?`, `kpp:text?`, `okpo:text?`, `okved:text?`, `postal_address:text?`, `contact_person_position:text?`, `contact_person_phone:text?`|
|practice_types|`id:uuid!`, `name:text!`, `description:text?`|
|specialties|`id:uuid!`, `code:text!`, `name:text!`, `qualification:text?`|
|teachers|`id:uuid!`, `last_name:text!`, `first_name:text!`, `middle_name:text?`, `position:text?`, `phone:text?`, `email:text?`|
|document_templates|`id:uuid!`, `code:text!`, `document_type_id:uuid?`, `practice_type_id:uuid?`, `professional_module:text?`, `name:text!`, `file_name:text?`, `file_path:text?`, `placeholders_json:jsonb?`, `version:integer!`, `is_active:boolean!`, `created_at:timestamp with time zone!`|
|practice_type_document_requirements|`id:uuid!`, `practice_type_id:uuid!`, `document_type_id:uuid!`, `is_required:boolean!`|
|professional_modules|`id:uuid!`, `code:text!`, `name:text!`, `specialty_id:uuid?`, `description:text?`|
|student_groups|`id:uuid!`, `name:text!`, `specialty_id:uuid!`, `admission_year:integer!`, `graduation_year:integer!`, `education_form:text?`|
|users|`id:uuid!`, `email:text!`, `password_hash:text!`, `role:text!`, `is_active:boolean!`, `teacher_id:uuid?`, `display_name:text!`, `created_at:timestamp with time zone!`, `last_login_at:timestamp with time zone?`|
|practice_catalog|`id:uuid!`, `specialty_id:uuid!`, `professional_module_id:uuid?`, `practice_type_id:uuid?`, `name:text!`, `semester:integer!`, `hours:integer!`, `is_active:boolean!`|
|students|`id:uuid!`, `last_name:text!`, `first_name:text!`, `middle_name:text?`, `full_name_dative:text?`, `full_name_genitive:text?`, `group_id:uuid!`, `student_number:text?`, `phone:text?`, `email:text?`|
|audit_logs|`id:uuid!`, `user_id:uuid?`, `user_email:text!`, `role:text!`, `action:text!`, `entity_type:text!`, `entity_id:text!`, `old_values_json:jsonb?`, `new_values_json:jsonb?`, `ip_address:text?`, `user_agent:text?`, `trace_id:text?`, `created_at:timestamp with time zone!`|
|contracts|`id:uuid!`, `organization_id:uuid!`, `number:text!`, `sign_date:date?`, `valid_from:date!`, `valid_to:date!`, `status:text!`, `city:text!`, `program_level:text!`, `program_kind:text!`, `program_code:text!`, `program_name:text!`, `qualification:text!`, `rendered_values_json:jsonb?`, `created_at:timestamp with time zone!`, `updated_at:timestamp with time zone!`, `created_by_user_id:uuid?`|
|curriculum_plans|`id:uuid!`, `academic_year:text!`, `specialty_id:uuid!`, `admission_year:integer!`, `status:text!`, `source_file_name:text?`, `source_file_path:text?`, `import_rows_json:jsonb?`, `notes:text?`, `created_at:timestamp with time zone!`, `updated_at:timestamp with time zone!`, `created_by_user_id:uuid?`|
|notifications|`id:uuid!`, `student_id:uuid!`, `title:text!`, `message:text!`, `is_read:boolean!`, `link:text?`, `created_at:timestamp with time zone!`|
|contract_files|`id:uuid!`, `contract_id:uuid!`, `kind:text!`, `version:integer!`, `file_name:text!`, `file_path:text!`, `content_type:text!`, `size_bytes:integer!`, `uploaded_by_user_id:uuid?`, `created_at:timestamp with time zone!`|
|contract_premises|`id:uuid!`, `contract_id:uuid!`, `name:text!`, `address:text!`, `sort_order:integer!`|
|curriculum_practices|`id:uuid!`, `curriculum_plan_id:uuid!`, `professional_module_id:uuid?`, `practice_type_id:uuid?`, `name:text!`, `semester:integer!`, `course:integer?`, `hours:integer!`, `planned_start:date?`, `planned_end:date?`, `sort_order:integer!`|
|practices|`id:uuid!`, `group_id:uuid!`, `teacher_id:uuid?`, `practice_type_id:uuid?`, `name:text!`, `professional_module:text?`, `course:integer?`, `hours:integer?`, `start_date:date!`, `end_date:date!`, `status:text!`, `created_at:timestamp with time zone!`, `curriculum_practice_id:uuid?`, `academic_year:text?`|
|practice_contracts|`practice_id:uuid!`, `contract_id:uuid!`, `created_at:timestamp with time zone!`|
|practice_stages|`id:uuid!`, `practice_id:uuid!`, `order:integer!`, `name:text!`, `description:text?`, `planned_start:date?`, `planned_end:date?`|
|practice_participants|`id:uuid!`, `practice_id:uuid!`, `student_id:uuid!`, `organization_id:uuid?`, `external_supervisor_name:text?`, `external_supervisor_phone:text?`, `external_supervisor_position:text?`, `status:text!`, `result:text?`, `progress_percent:integer!`, `current_stage_id:uuid?`, `place_type:text?`|
|assessments|`id:uuid!`, `participant_id:uuid!`, `teacher_id:uuid?`, `grade:text?`, `result:text!`, `comment:text?`, `assessed_at:timestamp with time zone?`, `assessed_by_user_id:uuid?`|
|diary_entries|`id:uuid!`, `participant_id:uuid!`, `date:date!`, `work_description:text!`, `supervisor_mark:text?`, `sort_order:integer!`|
|participant_stages|`id:uuid!`, `participant_id:uuid!`, `stage_id:uuid!`, `status:text!`, `completed_at:timestamp with time zone?`|
|tasks|`id:uuid!`, `participant_id:uuid?`, `practice_id:uuid?`, `title:text!`, `description:text?`, `deadline:date?`, `status:text!`, `teacher_comment:text?`, `is_group:boolean!`, `created_at:timestamp with time zone!`, `group_task_id:uuid?`, `reviewed_at:timestamp with time zone?`, `reviewed_by_user_id:uuid?`|
|document_reviews|`id:uuid!`, `document_id:uuid!`, `document_version_id:uuid!`, `reviewer_user_id:uuid!`, `decision:text!`, `comment:text?`, `created_at:timestamp with time zone!`|
|document_versions|`id:uuid!`, `document_id:uuid!`, `version_number:integer!`, `file_name:text!`, `file_path:text!`, `content_type:text!`, `size_bytes:integer!`, `source:text!`, `teacher_comment:text?`, `created_at:timestamp with time zone!`, `reviewed_by_user_id:uuid?`|
|documents|`id:uuid!`, `participant_id:uuid!`, `template_id:uuid?`, `document_type_id:uuid!`, `name:text!`, `status:text!`, `content:text?`, `current_version_id:uuid?`, `created_at:timestamp with time zone!`, `updated_at:timestamp with time zone!`, `reviewed_at:timestamp with time zone?`, `reviewed_by_user_id:uuid?`|

Первичные ключи — `id` (`uuid`), кроме `practice_contracts` (составной `practice_id`, `contract_id`).
Внешние ключи определены в миграции; каскадные удаления не используются для общих таблиц.

## 3. Словарь перечислений и CHECK-ограничения

Все значения хранятся строками в camelCase; в C# — `[JsonConverter(typeof(JsonStringEnumConverter))]`
и `HasConversion<string>()`. В базе значения зафиксированы CHECK-ограничениями.

| Перечисление / поле | Значения | CHECK |
|---|---|---|
| `UserRole.users.role` | `admin`, `teacher` | `ck_users_role` |
| `PracticeStatus.practices.status` | `draft`, `planned`, `active`, `completed`, `cancelled` | `ck_practices_status` |
| `ParticipantStatus.practice_participants.status` | `assigned`, `notStarted`, `inProgress`, `completed`, `failed` | `ck_participants_status` |
| `PlaceType.practice_participants.place_type` | `NULL`, `organization`, `college` | `ck_participants_place_type` |
| `StageStatus.participant_stages.status` | `notStarted`, `inProgress`, `completed` | `ck_participant_stages_status` |
| `TaskStatus.tasks.status` | `assigned`, `inProgress`, `submitted`, `accepted`, `returned` | `ck_tasks_status` |
| `AssessmentResult.assessments.result` | `notAssessed`, `passed`, `failed` | `ck_assessments_result` |
| `AssessmentGrade.assessments.grade` | `NULL`, `5`, `4`, `3`, `2`, `зачтено`, `не зачтено` | `ck_assessments_grade` |
| `DocumentStatus.documents.status` | `notUploaded`, `draft`, `submitted`, `returned`, `accepted` | `ck_documents_status` |
| `DocumentSource.document_versions.source` | `generated`, `uploaded`, `seed` | `ck_document_versions_source` |
| `ReviewDecision.document_reviews.decision` | `accept`, `return` | `ck_document_reviews_decision` |
| `ContractStatus.contracts.status` | `draft`, `onApproval`, `active`, `expired`, `terminated` | `ck_contracts_status` |
| `ContractFileKind.contract_files.kind` | `generated`, `signedScan` | `ck_contract_files_kind` |
| `PlanStatus.curriculum_plans.status` | `draft`, `active`, `archived` | `ck_curriculum_plans_status` |

Дополнительные CHECK: `ck_contracts_dates` (`valid_from <= valid_to`), `ck_practices_dates`
(`start_date <= end_date`), `ck_participants_progress` (`0..100`), `ck_contract_files_version`
и `ck_document_versions_number` (`>= 1`).

Русские подписи статусов (`statusLabel`) формирует staff API; студенческий сервис должен читать
их из ответа, а не дублировать константами.

## 4. Точные изменения на стороне студенческого сервиса

1. Удалить `Database.Migrate()`, `EnsureCreated()` и демо-сидер из `Program.cs`: миграции и seed
   выполняет только staff-сервис.
2. Подключить `UseSnakeCaseNamingConvention()` (`EFCore.NamingConventions`) и задать явные
   `ToTable("...")` / `HasColumnName("...")` для таблиц, имена которых отличаются от канонических
   из раздела 2. Переименовывать или удалять колонки, которые использует staff, запрещено; новые
   поля добавляются nullable.
3. Считать staff-сервис владельцем схемы: не создавать и не удалять таблицы, не вести вторую
   таблицу истории миграций (`__EFMigrationsHistory` — одна, от staff-контекста).
4. Читать `progressPercent`, `status` и `statusLabel` из API/БД; не хардкодить `60`.
5. Использовать те же строковые значения перечислений (раздел 3) и форматы дат: `yyyy-MM-dd` для
   `date`, ISO 8601 со смещением для `timestamptz`.
6. Порядок локального запуска: сначала staff-миграции и seed, затем студенческий сервис.
7. При расхождении схемы сначала сравнить имена таблиц/колонок с разделом 2; если они PascalCase —
   пересоздать локальную БД (рекомендуется) либо добавить явные mapping-и и зафиксировать их здесь.
8. Общие таблицы (`documents`, `document_versions`, `notifications`, `tasks`) обновлять только в
   пределах своего владения: студент меняет содержимое/версии и статусы заданий, staff — проверки
   и статусы документов.

## 5. Порядок запуска и сброс

```bash
# 1. Чистая БД (только на локальной машине)
docker compose down -v
docker compose up -d db
# ожидать healthy от pg_isready

# 2. Staff: схема + миграции + seed
dotnet ef database update --project PracticeManager.Staff.Infrastructure \
  --startup-project PracticeManager.Staff.Api

# 3. Staff API
dotnet run --project PracticeManager.Staff.Api --no-launch-profile --urls http://localhost:5081

# 4. Студенческий сервис — только после успешного /ready staff API
```

Сброс состояния: `docker compose down -v`, затем повторить шаги 1–4. Частичный сброс без потери
схемы — только через API staff (статусы, документы), но не `EnsureCreated()`/.
В этой среде Docker daemon недоступен; проверка миграций выполнялась на временной пустой БД
`staff_acceptance_empty`, а интеграционные тесты — на локальном PostgreSQL с
`STAFF_TEST_FORCE_LOCAL=1`.

## 6. Общие эндпоинты и поля для студенческого фронтенда

Студенческий фронтенд получает данные через свой сервис, но следующим полям и конечным точкам
staff API он должен соответствовать:

| Назначение | Эндпоинт staff API | Ключи ответа |
|---|---|---|
| Справочники | `GET /api/v1/specialties`, `/groups`, `/students`, `/teachers`, `/professional-modules`, `/practice-types`, `/document-types`, `/practice-catalog` | `items[].id`, `code`, `name`, `groupName`, `specialtyId` |
| Практика | `GET /api/v1/practices`, `GET /api/v1/practices/{id}` | `status`, `statusLabel`, `startDate`, `endDate`, `teacherId`, `stages[]`, `participantCount` |
| Участник | `GET /api/v1/participants/{id}`, `GET /api/v1/practices/{id}/participants` | `studentId`, `organizationId`, `status`, `progressPercent`, `currentStageId`, `documentCount` |
| Этапы | `GET /api/v1/practices/{id}/stages` | `id`, `order`, `name`, `plannedStart`, `plannedEnd`; статус этапа — `participantStages[].status` |
| Документы | `GET /api/v1/participants/{id}/documents`, `GET /api/v1/documents/{id}` | `documentTypeId`, `status`, `currentVersionId`, `reviewedAt`, `reviews[]` |
| Задания | `GET /api/v1/participants/{id}/tasks`, `GET /api/v1/tasks` | `title`, `deadline`, `status`, `teacherComment`, `isGroup` |
| Аттестация | `GET /api/v1/participants/{id}/assessment` | `grade`, `result`, `comment`, `assessedAt` |
| Дневник | `GET /api/v1/participants/{id}/diary` | `date`, `workDescription`, `supervisorMark` |
| Уведомления | вставка staff через `notifications` | `studentId`, `title`, `message`, `isRead`, `link` |
| Готовность практики | `GET /api/v1/practices/{id}/readiness` | недостающие организация, договор, руководитель, документы |

Все ответы (кроме `/health`) требуют JWT `admin` или `teacher` и заголовок `X-Trace-Id`.
Студенческий сервис не должен вводить логин студента: в этой системе student login не предусмотрен.

## 7. Известные расхождения

- `progressPercent` вычисляется из завершённых этапов (`participant_stages`), а не хранится как
  константа: демо-данные показывают `50`, в то время как в иллюстративных макетах указано `60`.
- Даты начала/окончания практики хранятся как `date` без времени; токены даты — `yyyy-MM-dd`.
- Текущая БД `practice_portal` использовалась повторно smoke/errors-проверками, поэтому счётчики
  дашборда отличаются от первичного seed. Для проверки seed-логики используется изолированный
  тест `DashboardTests` и тестовая БД интеграционных тестов.
- DOCX генерируется только для договора и направления; `'characteristic'`, `'report'`, `'diary'`,
  `'individual-plan'`, приказ, график и аттестационный лист создаёт студенческий сервис.
