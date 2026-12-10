"use client";

import { useSearchParams, useRouter, usePathname } from "next/navigation";
import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import {
  ArrowLeft,
  CheckCircle2,
  Download,
  FileText,
  Pencil,
  Plus,
  RotateCcw,
} from "lucide-react";
import { DocumentRenderer } from "@/components/DocumentRenderer";
import {
  columnLabels,
  displayName,
  extraFields,
  resources,
  statusLabels,
  text,
  type Field,
  type Row,
  type Value,
} from "@/lib/staff/model";
import {
  recordFrom,
  staffFileUrl,
  staffRequest,
  toPage,
} from "@/lib/staff/client";
import { useStaffUser } from "./StaffShell";
import { CreateTaskButton } from "./TaskComposer";
import { DocumentsWorkspace } from "./DocumentsWorkspace";
import {
  Cell,
  DeleteButton,
  FileList,
  Modal,
  Pill,
  RecordForm,
  StaffState,
  StaffTable,
  StaffTitle,
  useLookups,
  useStaffAction,
} from "./StaffUI";

function RelatedRows({
  path,
  columns,
  href,
  actions,
}: {
  path: string;
  columns: string[];
  href?: (row: Row) => string;
  actions?: (row: Row) => React.ReactNode;
}) {
  const q = useQuery({
    queryKey: ["staff", "related", path],
    queryFn: async () =>
      toPage(
        await staffRequest(
          `${path}${path.includes("?") ? "&" : "?"}pageSize=200`,
        ),
      ),
  });
  return (
    <>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data?.items.length === 0}
      />
      {q.data && q.data.items.length > 0 && (
        <StaffTable
          rows={q.data.items}
          columns={columns}
          href={href}
          actions={actions}
        />
      )}
    </>
  );
}

export function StaffDetail({
  resource,
  id,
}: {
  resource: string;
  id: string;
}) {
  const user = useStaffUser(),
    router = useRouter(),
    pathname = usePathname(),
    search = useSearchParams();
  const action = useStaffAction();
  const lookups = useLookups();
  const [editor, setEditor] = useState<{
    title: string;
    fields: Field[];
    path: string;
    method?: string;
    initial?: Partial<Row>;
  } | null>(null);
  const query = useQuery({
    queryKey: ["staff", "detail", resource, id],
    queryFn: () => staffRequest<Record<string, Value>>(`${resource}/${id}`),
  });
  const row = query.data ? recordFrom(query.data, resource) : undefined;
  const [comment, setComment] = useState("");
  const tab = search.get("tab") ?? "overview";
  const tabs =
    resource === "practices"
      ? [
          ["overview", "Информация"],
          ["stages", "Этапы"],
          ["participants", "Студенты"],
        ]
      : resource === "participants"
        ? [
            ["overview", "Прохождение"],
            ["documents", "Документы"],
            ["tasks", "Задания"],
            ["diary", "Дневник"],
            ["assignment", "Отчёт по заданию"],
            ["assessment", "Оценка"],
          ]
        : resource === "students"
          ? [
              ["overview", "Профиль"],
              ["documents", "Документы"],
              ["tasks", "Задания"],
              ["diary", "Дневник"],
              ["assessment", "Оценки"],
            ]
        : resource === "curriculum-plans"
          ? [
              ["overview", "Информация"],
              ["rows", "Практики плана"],
              ["import", "Импорт"],
            ]
          : resource === "contracts"
            ? [
                ["overview", "Реквизиты"],
                ["practices", "Практики"],
                ["participants", "Студенты"],
                ["files", "Файлы"],
              ]
            : [["overview", "Информация"]];
  const editing = (
    fields: Field[],
    path: string,
    title: string,
    initial?: Partial<Row>,
    method = "POST",
  ) => setEditor({ fields, path, title, initial, method });
  const selectedVersion = query.data?.versions as Row[] | undefined;
  const versions = Array.isArray(selectedVersion) ? selectedVersion : [];
  const current =
    versions.find((v) => v.id === row?.currentVersionId) ?? versions.at(-1);
  const contractParticipants = Array.isArray(query.data?.participants)
    ? (query.data.participants as Row[]).map((participant) => ({
        ...participant,
        studentName: participant.studentName ?? participant.fullName,
      }))
    : [];
  const contractPracticeIds = Array.isArray(row?.practiceIds)
    ? (row.practiceIds as Value[]).map(String)
    : Array.isArray(query.data?.practices)
      ? (query.data.practices as Row[]).map((practice) => String(practice.id))
      : [];
  const listHref =
    resource === "participants"
      ? `/staff/practices/${row?.practiceId}?manage=1&tab=participants`
      : resource === "documents"
        ? `/staff/participants/${row?.participantId}?tab=documents&stageId=${row?.practiceStageId}`
        : `/staff/${resource}`;
  const contractStatuses: Record<string, string[]> = {
    draft: ["onApproval"],
    onApproval: ["active", "draft"],
    active: ["terminated", "expired"],
    expired: [],
    terminated: [],
  };
  const practiceStatuses: Record<string, string[]> = {
    draft: ["planned", "cancelled"],
    planned: ["active", "cancelled"],
    active: ["cancelled"],
    completed: [],
    cancelled: [],
  };
  return (
    <>
      <button
        type="button"
        className="staff-back"
        onClick={() => {
          let previous = "";
          try {
            const stack: string[] = JSON.parse(
              sessionStorage.getItem("staff:history") ?? "[]",
            );
            previous =
              [...stack].reverse().find((path) => path !== pathname) ?? "";
          } catch {
            /* ignore */
          }
          if (previous) router.back();
          else router.push(listHref);
        }}
      >
        <ArrowLeft size={15} />
        Назад
        {resource === "participants" && (
          <span className="staff-back-context">· к практике</span>
        )}
      </button>
      <StaffState loading={query.isPending} error={query.error} />
      {row && (
        <>
          <StaffTitle
            subtitle={
              resource === "documents"
                ? `${row.stageCode ?? ""} · ${row.studentName ?? ""}`
                : undefined
            }
            title={
              resource === "participants"
                ? (lookups.data?.participants
                    .find((p) => p.id === id)
                    ?.name?.toString() ?? "Студент на практике")
                : displayName(row)
            }
            actions={
              <>
                {row.status && <Pill value={row.status} />}{" "}
                {resources[resource] &&
                  !resources[resource].readonly &&
                  (user.role === "admin" || resource === "tasks") && (
                    <button
                      className="btn btn-secondary"
                      onClick={() =>
                        editing(
                          resources[resource].fields,
                          `${resource}/${id}`,
                          "Изменить",
                          row,
                          "PATCH",
                        )
                      }
                    >
                      <Pencil size={15} />
                      Изменить
                    </button>
                  )}
              </>
            }
          />
          {resource !== "documents" && (
            <div
              className="staff-tabs"
              role="tablist"
              aria-label="Раздел карточки"
            >
              {tabs.map(([key, label]) => (
                <button
                  key={key}
                  role="tab"
                  aria-selected={tab === key}
                  className={tab === key ? "selected" : ""}
                  onClick={() => {
                    const next = new URLSearchParams(search.toString());
                    next.set("tab", key);
                    router.replace(`${pathname}?${next.toString()}`, {
                      scroll: false,
                    });
                  }}
                >
                  {label}
                </button>
              ))}
            </div>
          )}
          {resource === "documents" ? (
            <>
              <div className="staff-document-grid">
                <section className="staff-document-main">
                  <div className="staff-section-heading">
                    <h2>{String(current?.fileName ?? "Файл не загружен")}</h2>
                    {current && (
                      <a
                        href={staffFileUrl(
                          `documents/${id}/versions/${current.id}/download`,
                        )}
                        className="btn btn-secondary"
                        download
                      >
                        <Download size={16} />
                        Скачать
                      </a>
                    )}
                  </div>
                  <div className="staff-preview">
                    <DocumentRenderer
                      previewUrl={
                        current
                          ? staffFileUrl(
                              `documents/${id}/versions/${current.id}/download`,
                            )
                          : null
                      }
                      fileName={current ? String(current.fileName) : null}
                      version={current ? Number(current.versionNumber) : null}
                    />
                  </div>
                  <div className="staff-section-heading">
                    <h2>История версий</h2>
                  </div>
                  <StaffTable
                    rows={versions}
                    columns={["versionNumber", "fileName", "createdAt"]}
                    actions={(version) => (
                      <a
                        className="icon-btn"
                        title="Скачать версию"
                        aria-label="Скачать версию"
                        href={staffFileUrl(
                          `documents/${id}/versions/${version.id}/download`,
                        )}
                        download
                      >
                        <Download size={16} />
                      </a>
                    )}
                  />
                </section>
                <aside className="staff-review-panel">
                  <h2>Проверка документа</h2>
                  <dl className="staff-facts">
                    <div>
                      <dt>Студент</dt>
                      <dd>
                        <Cell
                          field="participantId"
                          value={row.participantId}
                          lookups={lookups.data}
                        />
                      </dd>
                    </div>
                    <div>
                      <dt>Статус</dt>
                      <dd>
                        <Pill value={row.status} />
                      </dd>
                    </div>
                  </dl>
                  <label className="staff-field">
                    Комментарий
                    <textarea
                      className="input"
                      rows={5}
                      value={comment}
                      onChange={(e) => setComment(e.target.value)}
                    />
                  </label>
                  <div className="flex flex-wrap gap-2">
                    <button
                      className="btn btn-primary"
                      disabled={action.busy || !current}
                      onClick={async () => {
                        if (
                          await action.run(`documents/${id}/review`, {
                            decision: "accept",
                            comment,
                            versionId: row.currentVersionId ?? null,
                          })
                        )
                          setComment("");
                      }}
                    >
                      <CheckCircle2 size={16} />
                      Принять
                    </button>
                    <button
                      className="btn btn-danger"
                      disabled={
                        action.busy || !current || comment.trim().length < 5
                      }
                      onClick={async () => {
                        if (
                          await action.run(`documents/${id}/review`, {
                            decision: "return",
                            comment,
                            versionId: row.currentVersionId ?? null,
                          })
                        )
                          setComment("");
                      }}
                    >
                      <RotateCcw size={16} />
                      Вернуть
                    </button>
                  </div>
                  <div className="staff-section-heading">
                    <h2>Бумажный экземпляр</h2>
                  </div>
                  <label className="staff-field">
                    Статус печати
                    <select
                      className="input"
                      value={String(row.printStatus ?? "notSubmitted")}
                      disabled={action.busy}
                      onChange={(e) =>
                        void action.run(
                          `documents/${id}/print-status`,
                          { printStatus: e.target.value },
                          "PATCH",
                        )
                      }
                    >
                      {[
                        "notSubmitted",
                        "submitted",
                        "accepted",
                        "returned",
                      ].map((s) => (
                        <option key={s} value={s}>
                          {statusLabels[s]}
                        </option>
                      ))}
                    </select>
                  </label>
                  <button
                    className="btn btn-secondary"
                    onClick={() =>
                      editing(
                        [{ key: "dueDate", label: "Срок сдачи", type: "date" }],
                        `documents/${id}/deadline`,
                        "Срок сдачи",
                        row,
                        "PATCH",
                      )
                    }
                  >
                    Срок: {text(row.dueDate)}
                  </button>
                  <button
                    className="btn btn-ghost"
                    onClick={() =>
                      editing(
                        [
                          {
                            key: "summary",
                            label: "Комментарий",
                            type: "textarea",
                            required: true,
                          },
                        ],
                        `documents/${id}/comments`,
                        "Добавить комментарий",
                      )
                    }
                  >
                    <Plus size={16} />
                    Комментарий
                  </button>
                </aside>
              </div>
              <section className="staff-section">
                <h2>Комментарии и решения</h2>
                {Array.isArray(query.data?.reviews) &&
                (query.data.reviews as Row[]).length > 0 ? (
                  <div className="staff-timeline">
                    {(query.data.reviews as Row[])
                      .slice()
                      .reverse()
                      .map((review) => (
                        <article key={review.id}>
                          <div className="flex flex-wrap items-center justify-between gap-2">
                            <strong>
                              {String(review.authorName ?? "Преподаватель")}
                            </strong>
                            <span className="text-[12px] text-muted">
                              {text(review.createdAt)}
                            </span>
                          </div>
                          <p className="mt-2 whitespace-pre-wrap text-[14px]">
                            {String(
                              review.comment ??
                                review.summary ??
                                "Документ принят.",
                            )}
                          </p>
                        </article>
                      ))}
                  </div>
                ) : (
                  <StaffState empty />
                )}
              </section>
            </>
          ) : (
            <>
              {tab === "overview" && (
                <section className="staff-section">
                  <dl className="staff-facts staff-facts-grid">
                    {(resources[resource]?.fields ?? []).map((field) => (
                      <div key={field.key}>
                        <dt>{field.label}</dt>
                        <dd>
                          <Cell
                            field={field.key}
                            value={row[field.key]}
                            lookups={lookups.data}
                          />
                        </dd>
                      </div>
                    ))}
                  </dl>
                  {resource === "organizations" && (
                    <OrganizationContracts organizationId={id} />
                  )}
                  {resource === "teachers" && (
                    <TeacherPractices teacherId={id} />
                  )}
                  {resource === "students" && (
                    <StudentPractices studentId={id} />
                  )}
                  {resource === "practices" && (
                    <>
                      <div className="staff-section-heading">
                        <h2>Состояние практики</h2>
                        <div className="flex flex-wrap gap-2">
                          {(user.role === "admin"
                            ? practiceStatuses[String(row.status)]?.filter(
                                (status) => status !== "active",
                              )
                            : []
                          )?.map((status) => (
                            <button
                              key={status}
                              className={`btn ${status === "cancelled" ? "btn-ghost" : "btn-primary"}`}
                              disabled={action.busy}
                              onClick={() =>
                                void action.run(`practices/${id}/status`, {
                                  status,
                                })
                              }
                            >
                              {status === "active"
                                ? "Начать практику"
                                : status === "completed"
                                  ? "Завершить практику"
                                  : status === "cancelled"
                                    ? "Отменить практику"
                                    : "Запланировать"}
                            </button>
                          ))}
                        </div>
                      </div>
                      <RelatedRows
                        path={`practices/${id}/participants`}
                        columns={["studentId", "organizationId", "status"]}
                        href={(r) => `/staff/participants/${r.id}`}
                      />
                    </>
                  )}
                  {resource === "participants" && (
                    <>
                      <div className="staff-section-heading">
                        <h2>Этапы практики</h2>
                        {user.role === "admin" && (
                          <button
                            className="btn btn-secondary"
                            onClick={() =>
                              editing(
                                extraFields.participants,
                                `participants/${id}`,
                                "Распределение студента",
                                row,
                                "PATCH",
                              )
                            }
                          >
                            <Pencil size={16} />
                            Распределение
                          </button>
                        )}
                      </div>
                      <StaffTable
                        rows={(query.data?.stages as Row[]) ?? []}
                        columns={[
                          "name",
                          "status",
                          "plannedHours",
                          "completedHours",
                        ]}
                        actions={(stage) => (
                          <button
                            className="icon-btn"
                            title="Изменить прогресс"
                            aria-label="Изменить прогресс"
                            onClick={() =>
                              editing(
                                [
                                  {
                                    key: "status",
                                    label: "Статус",
                                    type: "select",
                                    options: [
                                      "notStarted",
                                      "inProgress",
                                      "completed",
                                    ],
                                    required: true,
                                  },
                                  {
                                    key: "completedHours",
                                    label: "Фактические часы",
                                    type: "number",
                                    required: true,
                                  },
                                ],
                                `participants/${id}/stages/${stage.stageId}`,
                                String(stage.name),
                                stage,
                                "PATCH",
                              )
                            }
                          >
                            <Pencil size={16} />
                          </button>
                        )}
                      />
                    </>
                  )}
                  {resource === "contracts" && (
                    <div className="staff-section-heading">
                      <h2>Состояние договора</h2>
                      <div className="flex flex-wrap gap-2">
                        {contractStatuses[String(row.status)]?.map((status) => (
                          <button
                            key={status}
                            className="btn btn-secondary"
                            disabled={action.busy}
                            onClick={() =>
                              void action.run(`contracts/${id}/status`, {
                                status,
                              })
                            }
                          >
                            {statusLabels[status]}
                          </button>
                        ))}
                      </div>
                    </div>
                  )}
                  {resource === "curriculum-plans" && user.role === "admin" && (
                    <div className="staff-section-heading">
                      <h2>Публикация плана</h2>
                      <div className="flex gap-2">
                        {["draft", "active", "archived"]
                          .filter((status) => status !== row.status)
                          .map((status) => (
                            <button
                              className="btn btn-secondary"
                              key={status}
                              disabled={action.busy}
                              onClick={() =>
                                void action.run(
                                  `curriculum-plans/${id}`,
                                  { status },
                                  "PATCH",
                                )
                              }
                            >
                              {statusLabels[status]}
                            </button>
                          ))}
                      </div>
                    </div>
                  )}
                  {resource === "document-templates" && (
                    <>
                      <div className="staff-section-heading">
                        <h2>Файл и публикация</h2>
                        <button
                          className="btn btn-secondary"
                          disabled={action.busy}
                          onClick={() =>
                            void action.run(
                              `document-templates/${id}/activate`,
                              {},
                            )
                          }
                        >
                          {row.isActive ? "Деактивировать" : "Активировать"}
                        </button>
                      </div>
                      <FileList resource="document-templates" id={id} />
                      <TemplateValidation id={id} />
                    </>
                  )}
                  {resource === "tasks" && (
                    <>
                      <div className="staff-section-heading">
                        <h2>Проверка задания</h2>
                        <Pill value={row.status} />
                      </div>
                      <label className="staff-field">
                        Комментарий
                        <textarea
                          className="input"
                          rows={3}
                          value={comment}
                          onChange={(e) => setComment(e.target.value)}
                        />
                      </label>
                      <div className="mt-3 flex gap-2">
                        <button
                          className="btn btn-primary"
                          disabled={action.busy}
                          onClick={() =>
                            void action.run(`tasks/${id}/review`, {
                              decision: "accept",
                              comment,
                            })
                          }
                        >
                          <CheckCircle2 size={16} />
                          Принять
                        </button>
                        <button
                          className="btn btn-danger"
                          disabled={action.busy || comment.trim().length < 5}
                          onClick={() =>
                            void action.run(`tasks/${id}/review`, {
                              decision: "return",
                              comment,
                            })
                          }
                        >
                          <RotateCcw size={16} />
                          Вернуть
                        </button>
                      </div>
                    </>
                  )}
                </section>
              )}
              {resource === "practices" && tab === "stages" && (
                <>
                  <div className="staff-section-heading">
                    <h2>Периоды прохождения практики</h2>
                    {user.role === "admin" && (
                      <button
                        className="btn btn-primary"
                        onClick={() =>
                          editing(
                            extraFields.stages,
                            `practices/${id}/stages`,
                            "Новый этап",
                          )
                        }
                      >
                        <Plus size={16} />
                        Добавить этап
                      </button>
                    )}
                  </div>
                  <RelatedRows
                    path={`practices/${id}/stages`}
                    columns={[
                      "order",
                      "code",
                      "plannedStart",
                      "plannedEnd",
                      "plannedHours",
                      "teacherId",
                    ]}
                    actions={
                      user.role === "admin"
                        ? (stage) => (
                            <>
                              <button
                                className="icon-btn"
                                title="Изменить"
                                aria-label="Изменить"
                                onClick={() =>
                                  editing(
                                    extraFields.stages,
                                    `practices/${id}/stages/${stage.id}`,
                                    "Изменить этап",
                                    stage,
                                    "PATCH",
                                  )
                                }
                              >
                                <Pencil size={16} />
                              </button>
                              <DeleteButton
                                path={`practices/${id}/stages/${stage.id}`}
                              />
                            </>
                          )
                        : undefined
                    }
                  />
                </>
              )}
              {resource === "practices" && tab === "participants" && (
                <>
                  <div className="staff-section-heading">
                    <h2>Студенты практики</h2>
                    {user.role === "admin" && (
                      <button
                        className="btn btn-primary"
                        onClick={() =>
                          editing(
                            extraFields.participants,
                            `practices/${id}/participants`,
                            "Назначить студента",
                          )
                        }
                      >
                        <Plus size={16} />
                        Добавить студента
                      </button>
                    )}
                  </div>
                  <RelatedRows
                    path={`practices/${id}/participants`}
                    columns={[
                      "studentId",
                      "organizationId",
                      "externalSupervisorName",
                      "status",
                    ]}
                    href={(p) => `/staff/participants/${p.id}`}
                    actions={
                      user.role === "admin"
                        ? (p) => (
                            <DeleteButton
                              path={`practices/${id}/participants/${p.id}`}
                            />
                          )
                        : undefined
                    }
                  />
                </>
              )}
              {resource === "students" && tab === "documents" && (
                <section className="staff-section staff-documents-tab">
                  <DocumentsWorkspace studentId={id} embedded />
                </section>
              )}
              {resource === "students" && tab === "tasks" && (
                <StudentTasks studentId={id} />
              )}
              {resource === "students" && tab === "diary" && (
                <StudentDiary studentId={id} />
              )}
              {resource === "students" && tab === "assessment" && (
                <StudentAssessments studentId={id} />
              )}
              {resource === "participants" && tab === "documents" && (
                <section className="staff-section staff-documents-tab">
                  <DocumentsWorkspace participantId={id} embedded />
                </section>
              )}
              {resource === "participants" &&
                ["tasks", "diary"].includes(tab) && (
                  <>
                    <div className="staff-section-heading">
                      <h2>{tab === "diary" ? "Дневник" : "Задания"}</h2>
                      {tab === "tasks" && (
                        <CreateTaskButton participantId={id}/>
                      )}
                    </div>
                    <RelatedRows
                      path={`participants/${id}/${tab}`}
                      columns={
                        tab === "tasks"
                          ? ["title", "deadline", "status"]
                          : ["date", "workDescription", "supervisorMark"]
                      }
                      href={
                        tab === "diary"
                          ? undefined
                          : (r) => `/staff/${tab}/${r.id}`
                      }
                      actions={
                        tab === "diary"
                          ? (entry) => (
                              <button
                                className="icon-btn"
                                title="Отметка руководителя"
                                aria-label="Отметка руководителя"
                                onClick={() =>
                                  editing(
                                    [
                                      {
                                        key: "supervisorMark",
                                        label: "Отметка руководителя",
                                        type: "textarea",
                                      },
                                    ],
                                    `diary/${entry.id}`,
                                    "Проверка дневника",
                                    entry,
                                    "PATCH",
                                  )
                                }
                              >
                                <Pencil size={16} />
                              </button>
                            )
                          : undefined
                      }
                    />
                  </>
                )}
              {resource === "participants" && tab === "assignment" && (
                <AssignmentPanel
                  participantId={id}
                  onEdit={() =>
                    editing(
                      [
                        { key: "title", label: "Название", required: true },
                        {
                          key: "instructorContent",
                          label: "Содержание задания",
                          type: "textarea",
                          required: true,
                        },
                        {
                          key: "requirements",
                          label: "Требования",
                          type: "textarea",
                        },
                      ],
                      `participants/${id}/assignment`,
                      "Выдать задание на практику",
                    )
                  }
                />
              )}
              {resource === "participants" && tab === "assessment" && (
                <AssessmentPanel
                  participantId={id}
                  edit={(assessment) =>
                    editing(
                      extraFields.assessments,
                      `participants/${id}/assessment`,
                      "Итоговая оценка",
                      assessment ?? {
                        assessedAt: new Date().toISOString().slice(0, 10),
                        result: "passed",
                      },
                      "PUT",
                    )
                  }
                />
              )}
              {resource === "curriculum-plans" && tab === "rows" && (
                <>
                  <div className="staff-section-heading">
                    <h2>Практики учебного плана</h2>
                    <button
                      className="btn btn-primary"
                      onClick={() =>
                        editing(
                          extraFields["curriculum-practices"],
                          `curriculum-plans/${id}/practices`,
                          "Добавить практику",
                        )
                      }
                    >
                      <Plus size={16} />
                      Добавить практику
                    </button>
                  </div>
                  <RelatedRows
                    path={`curriculum-plans/${id}/practices`}
                    columns={[
                      "name",
                      "professionalModuleId",
                      "practiceTypeId",
                      "course",
                      "semester",
                      "hours",
                    ]}
                    actions={(r) => (
                      <>
                        <button
                          className="icon-btn"
                          title="Изменить"
                          aria-label="Изменить"
                          onClick={() =>
                            editing(
                              extraFields["curriculum-practices"],
                              `curriculum-plans/${id}/practices/${r.id}`,
                              "Изменить практику плана",
                              r,
                              "PATCH",
                            )
                          }
                        >
                          <Pencil size={16} />
                        </button>
                        <DeleteButton
                          path={`curriculum-plans/${id}/practices/${r.id}`}
                        />
                      </>
                    )}
                  />
                </>
              )}
              {resource === "curriculum-plans" && tab === "import" && (
                <ImportPanel planId={id} />
              )}
              {resource === "contracts" && tab === "participants" && (
                <>
                  <div className="staff-section-heading">
                    <h2>Студенты по договору</h2>
                    <ContractParticipantsEditor
                      contractId={id}
                      practiceIds={contractPracticeIds}
                      selected={
                        contractParticipants.map((p) => String(p.id))
                      }
                    />
                  </div>
                  <StaffState
                    loading={query.isPending}
                    empty={contractParticipants.length === 0}
                  />
                  {contractParticipants.length > 0 && (
                    <StaffTable
                      rows={contractParticipants}
                      columns={[
                        "studentName",
                        "practiceName",
                        "status",
                        "progressPercent",
                      ]}
                      href={(p) => `/staff/participants/${p.id}`}
                    />
                  )}
                </>
              )}
              {resource === "contracts" && tab === "files" && (
                <FileList resource="contracts" id={id} />
              )}
              {resource === "contracts" && tab === "practices" && (
                <>
                  <div className="staff-section-heading">
                    <h2>Практики по договору</h2>
                    <button
                      className="btn btn-primary"
                      onClick={() =>
                        editing(
                          [
                            {
                              key: "practiceId",
                              label: "Практика",
                              reference: "practices",
                              required: true,
                            },
                          ],
                          `contracts/${id}/practices`,
                          "Связать практику",
                        )
                      }
                    >
                      <Plus size={16} />
                      Связать практику
                    </button>
                  </div>
                  <RelatedRows
                    path={`contracts/${id}/practices`}
                    columns={["name", "groupId", "status"]}
                    href={(p) => `/staff/practices/${p.id}`}
                    actions={(p) => (
                      <DeleteButton
                        path={`contracts/${id}/practices/${p.id}`}
                      />
                    )}
                  />
                </>
              )}
            </>
          )}
        </>
      )}
      {editor && (
        <RecordForm
          key={editor.path}
          {...editor}
          onClose={() => setEditor(null)}
        />
      )}
    </>
  );
}

function TemplateValidation({ id }: { id: string }) {
  const [result, setResult] = useState<{
      valid: boolean;
      issues: string[];
    } | null>(null),
    [error, setError] = useState<Error | null>(null),
    [busy, setBusy] = useState(false);
  return (
    <div className="mt-5">
      <button
        className="btn btn-secondary"
        disabled={busy}
        onClick={async () => {
          setBusy(true);
          setError(null);
          try {
            setResult(
              await staffRequest(`document-templates/${id}/validate`, {
                method: "POST",
              }),
            );
          } catch (error) {
            setError(error as Error);
          } finally {
            setBusy(false);
          }
        }}
      >
        <CheckCircle2 size={16} />
        Проверить шаблон
      </button>
      {result && (
        <p
          role="status"
          className={`mt-3 text-[13px] ${result.valid ? "text-success" : "text-danger"}`}
        >
          {result.valid ? "Шаблон прошёл проверку." : result.issues.join(" ")}
        </p>
      )}
      <StaffState error={error} />
    </div>
  );
}

function AssessmentPanel({
  participantId,
  edit,
}: {
  participantId: string;
  edit: (row: Row | null) => void;
}) {
  const query = useQuery({
    queryKey: ["staff", "assessment", participantId],
    queryFn: () =>
      staffRequest<Row | null>(`participants/${participantId}/assessment`),
  });
  const assessment = query.data ?? null;
  return (
    <section className="staff-section">
      <div className="staff-section-heading">
        <h2>Итоговая оценка</h2>
        <button
          className="btn btn-primary"
          onClick={() => edit(assessment)}
        >
          <Pencil size={16} />
          {assessment ? "Изменить оценку" : "Выставить оценку"}
        </button>
      </div>
      <StaffState
        loading={query.isPending}
        error={query.error}
        empty={query.isSuccess && !assessment}
      />
      {assessment && (
        <dl className="staff-facts staff-facts-grid">
          {["grade", "result", "assessedAt", "comment"].map((key) => (
            <div key={key}>
              <dt>{columnLabels[key] ?? "Дата оценки"}</dt>
              <dd>{text(assessment[key])}</dd>
            </div>
          ))}
        </dl>
      )}
    </section>
  );
}
function AssignmentPanel({
  participantId,
  onEdit,
}: {
  participantId: string;
  onEdit: () => void;
}) {
  const q = useQuery({
      queryKey: ["staff", "assignment", participantId],
      queryFn: () =>
        staffRequest<Row | null>(`participants/${participantId}/assignment`),
    }),
    action = useStaffAction();
  const [comment, setComment] = useState("");
  return (
    <section className="staff-section">
      <div className="staff-section-heading">
        <h2>Задание на практику</h2>
        <button className="btn btn-secondary" onClick={onEdit}>
          <Plus size={16} />
          Выдать задание
        </button>
      </div>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data === null}
      />
      {q.data && (
        <>
          <h3 className="font-semibold">{String(q.data.title)}</h3>
          <p className="mt-3 whitespace-pre-wrap">
            {String(q.data.instructorContent ?? "")}
          </p>
          <p className="mt-2 whitespace-pre-wrap text-muted">
            {String(q.data.requirements ?? "")}
          </p>
          <div className="staff-section-heading">
            <h2>Отчёт студента</h2>
            <Pill value={q.data.status} />
          </div>
          <dl className="staff-facts">
            {[
              ["completedTasks", "Выполненные работы"],
              ["acquiredSkills", "Приобретённые навыки"],
              ["didacticUnits", "Дидактические единицы"],
            ].map(([key, label]) => (
              <div key={key}>
                <dt>{label}</dt>
                <dd className="whitespace-pre-wrap">{text(q.data?.[key])}</dd>
              </div>
            ))}
          </dl>
          <label className="staff-field mt-4">
            Комментарий
            <textarea
              className="input"
              rows={3}
              value={comment}
              onChange={(e) => setComment(e.target.value)}
            />
          </label>
          <div className="mt-3 flex gap-2">
            <button
              className="btn btn-primary"
              disabled={action.busy || q.data.status !== "submitted"}
              onClick={() =>
                void action.run(
                  `participants/${participantId}/assignment/review`,
                  { decision: "accept", comment },
                )
              }
            >
              Принять отчёт
            </button>
            <button
              className="btn btn-danger"
              disabled={
                action.busy ||
                q.data.status !== "submitted" ||
                comment.trim().length < 5
              }
              onClick={() =>
                void action.run(
                  `participants/${participantId}/assignment/review`,
                  { decision: "return", comment },
                )
              }
            >
              Вернуть отчёт
            </button>
          </div>
        </>
      )}
    </section>
  );
}

function ImportPanel({ planId }: { planId: string }) {
  const [file, setFile] = useState<File | null>(null);
  const [preview, setPreview] = useState<{
    rows: Row[];
    errors: string[];
    token: string;
  } | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const action = useStaffAction();
  async function inspect() {
    if (!file) return;
    setBusy(true);
    setError("");
    try {
      const form = new FormData();
      form.set("file", file);
      setPreview(
        await staffRequest("curriculum-plans/import/preview", {
          method: "POST",
          body: form,
        }),
      );
    } catch (error) {
      setError((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <section className="staff-section">
      <div className="staff-section-heading">
        <h2>Импорт учебного плана</h2>
        <a
          className="btn btn-secondary"
          href={staffFileUrl("curriculum-plans/import-template")}
          download
        >
          <Download size={16} />
          Шаблон XLSX
        </a>
      </div>
      <div className="flex flex-wrap items-end gap-3">
        <label className="staff-field">
          Файл учебного плана
          <input
            className="input"
            type="file"
            accept=".xlsx"
            onChange={(e) => {
              setFile(e.target.files?.[0] ?? null);
              setPreview(null);
            }}
          />
        </label>
        <button
          className="btn btn-primary"
          disabled={!file || busy}
          onClick={() => void inspect()}
        >
          <FileText size={16} />
          {busy ? "Проверка…" : "Проверить файл"}
        </button>
      </div>
      {error && (
        <p role="alert" className="staff-form-error">
          {error}
        </p>
      )}
      {preview && (
        <>
          <div className="staff-section-heading">
            <h2>{preview.rows.length} строк</h2>
            <button
              className="btn btn-primary"
              disabled={preview.errors.length > 0 || action.busy}
              onClick={async () => {
                if (
                  await action.run(
                    `curriculum-plans/${planId}/import/confirm`,
                    { token: preview.token },
                  )
                )
                  setPreview(null);
              }}
            >
              Подтвердить импорт
            </button>
          </div>
          {preview.errors.length > 0 && (
            <ul className="staff-form-error">
              {preview.errors.map((e, i) => (
                <li key={i}>{e}</li>
              ))}
            </ul>
          )}
          <StaffTable
            rows={preview.rows}
            columns={["name", "course", "semester", "hours"]}
          />
        </>
      )}
    </section>
  );
}


function OrganizationContracts({ organizationId }: { organizationId: string }) {
  const q = useQuery({
    queryKey: ["staff", "context", "organizations", organizationId],
    queryFn: () =>
      staffRequest<{ organization: Row; contracts: Row[] }>(
        `organizations/${organizationId}/contracts`,
      ),
  });
  return (
    <>
      <div className="staff-section-heading">
        <h2>Договоры организации</h2>
      </div>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data?.contracts.length === 0}
      />
      {q.data && q.data.contracts.length > 0 && (
        <StaffTable
          rows={q.data.contracts}
          columns={["number", "validFrom", "validTo", "status"]}
          href={(contract) => `/staff/contracts/${contract.id}`}
        />
      )}
    </>
  );
}

function TeacherPractices({ teacherId }: { teacherId: string }) {
  const q = useQuery({
    queryKey: ["staff", "context", "teachers", teacherId],
    queryFn: () =>
      staffRequest<{ teacher: Row; practices: Row[] }>(
        `teachers/${teacherId}/practices`,
      ),
  });
  return (
    <>
      <div className="staff-section-heading">
        <h2>Практики преподавателя</h2>
      </div>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data?.practices.length === 0}
      />
      {q.data && q.data.practices.length > 0 && (
        <StaffTable
          rows={q.data.practices}
          columns={["name", "groupName", "startDate", "endDate", "status"]}
          href={(practice) => `/staff/practices/${practice.id}`}
        />
      )}
    </>
  );
}

function StudentPractices({ studentId }: { studentId: string }) {
  const q = useQuery({
    queryKey: ["staff", "context", "students", studentId],
    queryFn: () =>
      staffRequest<{ student: Row; participations: Row[] }>(
        `students/${studentId}/practices`,
      ),
  });
  return (
    <>
      <div className="staff-section-heading">
        <h2>Практики студента</h2>
      </div>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data?.participations.length === 0}
      />
      {q.data && q.data.participations.length > 0 && (
        <StaffTable
          rows={q.data.participations}
          columns={[
            "practiceName",
            "organizationName",
            "startDate",
            "endDate",
            "status",
          ]}
          href={(participation) =>
            `/staff/participants/${participation.participantId}`
          }
        />
      )}
    </>
  );
}

function StudentTasks({ studentId }: { studentId: string }) {
  const q = useQuery({
    queryKey: ["staff", "student", studentId, "tasks"],
    queryFn: async () => {
      const context = await staffRequest<{ participations: Row[] }>(
        `students/${studentId}/practices`,
      );
      const lists = await Promise.all(
        context.participations.map(async (participation) => {
          const tasks = await staffRequest<Row[]>(
            `participants/${participation.participantId}/tasks`,
          );
          return tasks.map((task) => ({
            ...task,
            practiceName: participation.practiceName,
            participantId: participation.participantId,
          }));
        }),
      );
      return lists.flat();
    },
  });
  return (
    <section className="staff-section">
      <div className="staff-section-heading">
        <h2>Задания студента</h2>
      </div>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data?.length === 0}
      />
      {q.data && q.data.length > 0 && (
        <StaffTable
          rows={q.data}
          columns={["title", "practiceName", "deadline", "status"]}
          href={(task) =>
            `/staff/participants/${task.participantId}?tab=tasks`
          }
        />
      )}
    </section>
  );
}

function StudentDiary({ studentId }: { studentId: string }) {
  const q = useQuery({
    queryKey: ["staff", "student", studentId, "diary"],
    queryFn: async () => {
      const context = await staffRequest<{ participations: Row[] }>(
        `students/${studentId}/practices`,
      );
      const lists = await Promise.all(
        context.participations.map(async (participation) => {
          const entries = await staffRequest<Row[]>(
            `participants/${participation.participantId}/diary`,
          );
          return entries.map((entry) => ({
            ...entry,
            practiceName: participation.practiceName,
            participantId: participation.participantId,
          }));
        }),
      );
      return lists.flat();
    },
  });
  return (
    <section className="staff-section">
      <div className="staff-section-heading">
        <h2>Дневник студента</h2>
      </div>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data?.length === 0}
      />
      {q.data && q.data.length > 0 && (
        <StaffTable
          rows={q.data}
          columns={["date", "practiceName", "workDescription", "supervisorMark"]}
          href={(entry) =>
            `/staff/participants/${entry.participantId}?tab=diary`
          }
        />
      )}
    </section>
  );
}

function StudentAssessments({ studentId }: { studentId: string }) {
  const q = useQuery({
    queryKey: ["staff", "student", studentId, "assessments"],
    queryFn: async () => {
      const context = await staffRequest<{ participations: Row[] }>(
        `students/${studentId}/practices`,
      );
      const rows = await Promise.all(
        context.participations.map(async (participation) => {
          const assessment = await staffRequest<Row | null>(
            `participants/${participation.participantId}/assessment`,
          );
          return assessment
            ? {
                ...assessment,
                practiceName: participation.practiceName,
                participantId: participation.participantId,
              }
            : null;
        }),
      );
      return rows.filter((row) => row !== null) as Row[];
    },
  });
  return (
    <section className="staff-section">
      <div className="staff-section-heading">
        <h2>Оценки студента</h2>
      </div>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data?.length === 0}
      />
      {q.data && q.data.length > 0 && (
        <StaffTable
          rows={q.data}
          columns={["practiceName", "grade", "result", "assessedAt", "comment"]}
          href={(assessment) =>
            `/staff/participants/${assessment.participantId}?tab=assessment`
          }
        />
      )}
    </section>
  );
}

function ContractParticipantsEditor({
  contractId,
  practiceIds,
  selected,
}: {
  contractId: string;
  practiceIds: string[];
  selected: string[];
}) {
  const lookups = useLookups();
  const cache = useQueryClient();
  const [open, setOpen] = useState(false);
  const [values, setValues] = useState<string[]>(selected);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const candidates = (lookups.data?.participants ?? []).filter((participant) =>
    practiceIds.includes(String(participant.practiceId)),
  );
  async function save() {
    setBusy(true);
    setError(null);
    try {
      await staffRequest(`contracts/${contractId}/participants`, {
        method: "PUT",
        body: JSON.stringify({ participantIds: values }),
      });
      await cache.invalidateQueries({
        queryKey: ["staff", "detail", "contracts", contractId],
      });
      setOpen(false);
    } catch (reason) {
      setError((reason as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <button
        className="btn btn-secondary"
        disabled={!practiceIds.length || lookups.isPending}
        onClick={() => {
          setValues(selected);
          setError(null);
          setOpen(true);
        }}
      >
        <Pencil size={16} />
        Изменить состав
      </button>
      {open && (
        <Modal
          title="Студенты по договору"
          onClose={() => setOpen(false)}
        >
          <div className="p-5">
            <p className="mb-4 text-[14px] text-muted">
              Отметьте студентов, которые будут указаны в договоре. Состав можно
              менять до активации договора.
            </p>
            {candidates.length ? (
              <div className="contract-participants-list">
                {candidates.map((participant) => (
                  <label key={participant.id}>
                    <input
                      type="checkbox"
                      checked={values.includes(String(participant.id))}
                      onChange={(event) =>
                        setValues((ids) =>
                          event.target.checked
                            ? [...ids, String(participant.id)]
                            : ids.filter(
                                (id) => id !== String(participant.id),
                              ),
                        )
                      }
                    />
                    <span>{String(participant.name ?? "Студент")}</span>
                  </label>
                ))}
              </div>
            ) : (
              <p className="text-[13px] text-muted">
                В практиках договора пока нет студентов.
              </p>
            )}
            {error && (
              <p role="alert" className="staff-form-error">
                {error}
              </p>
            )}
          </div>
          <div className="staff-modal-footer">
            <button
              className="btn btn-secondary"
              disabled={busy}
              onClick={() => setOpen(false)}
            >
              Отмена
            </button>
            <button
              className="btn btn-primary"
              disabled={busy}
              onClick={() => void save()}
            >
              <CheckCircle2 size={16} />
              {busy ? "Сохранение…" : "Сохранить"}
            </button>
          </div>
        </Modal>
      )}
    </>
  );
}
