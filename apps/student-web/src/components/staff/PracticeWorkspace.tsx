"use client";

import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useRef, useState } from "react";
import { Check, Download, Pencil, Plus, Play, Trash2, Upload } from "lucide-react";
import { staffFileUrl, staffRequest } from "@/lib/staff/client";
import { useToast } from "@/components/ToastProvider";
import {
  displayName,
  documentReady,
  extraFields,
  resources,
  text,
  type Row,
} from "@/lib/staff/model";
import { useStaffUser } from "./StaffShell";
import {
  Modal,
  MultiSelect,
  Pill,
  RecordForm,
  StaffState,
  StaffTitle,
  useLookups,
  useStaffAction,
} from "./StaffUI";

export type Workspace = {
  practices: Row[];
  practiceGroups: Row[];
  stages: Row[];
  participants: Row[];
  documents: Row[];
  groups: Row[];
  teachers: Row[];
  practiceTypes: Row[];
  documentTypes: Row[];
  requirements: Row[];
};
export const useWorkspace = () =>
  useQuery({
    queryKey: ["staff", "workspace"],
    queryFn: () => staffRequest<Workspace>("workspace"),
  });
export const groupName = (data: Workspace, id: unknown) =>
  String(data.groups.find((g) => g.id === id)?.name ?? "—");
export const practiceGroupIds = (data: Workspace, practiceId: unknown) =>
  (data.practiceGroups ?? [])
    .filter((link) => link.practiceId === practiceId)
    .map((link) => String(link.groupId));

export function PracticeWorkspace({ practiceId }: { practiceId?: string }) {
  const query = useWorkspace();
  return (
    <>
      <StaffState loading={query.isPending} error={query.error} />
      {query.data && (
        <PracticeContent data={query.data} practiceId={practiceId} />
      )}
    </>
  );
}

function PracticeContent({
  data,
  practiceId,
}: {
  data: Workspace;
  practiceId?: string;
}) {
  const user = useStaffUser(),
    router = useRouter(),
    params = useSearchParams();
  const [editor, setEditor] = useState<
    "stage" | "participant" | null
  >(null);
  const [createPractice, setCreatePractice] = useState(false);
  const selectedId = params.get("stageId");
  const selectedStage = data.stages.find((s) => s.id === selectedId);
  const initialPractice =
    data.practices.find((p) => p.id === selectedStage?.practiceId) ??
    data.practices.find((p) => p.id === practiceId) ??
    data.practices.find((p) =>
      data.stages.some(
        (s) => s.practiceId === p.id && s.status === "inProgress",
      ),
    ) ??
    data.practices[0];
  const moduleCode =
    params.get("module") ??
    String(
      (selectedStage
        ? data.practices.find((p) => p.id === selectedStage.practiceId)
        : initialPractice
      )?.professionalModule ?? "",
    );
  const modulePractices = data.practices.filter(
    (p) => p.professionalModule === moduleCode,
  );
  const practiceKind = (p: Row | undefined) => {
    const type = data.practiceTypes.find((t) => t.id === p?.practiceTypeId);
    const code = String(type?.code ?? "").trim();
    if (code) return code;
    const name = String(type?.name ?? "");
    if (name.includes("Преддиплом")) return "ПД";
    if (name.startsWith("Учебная")) return "УП";
    return "ПП";
  };
  const types = Array.from(new Set(modulePractices.map(practiceKind)));
  const kind = params.get("kind") ?? practiceKind(initialPractice);
  const groupOptions = Array.from(
    new Set(
      modulePractices.flatMap((p) => [
        String(p.groupId ?? ""),
        ...practiceGroupIds(data, p.id),
      ]),
    ),
  ).filter(Boolean);
  const groupId =
    params.get("groupId") ??
    (initialPractice?.groupId ? String(initialPractice.groupId) : "");
  const scopedPractices = practiceId
    ? modulePractices.filter((p) => p.id === practiceId)
    : modulePractices;
  const practices = scopedPractices.filter(
    (p) =>
      practiceKind(p) === kind &&
      (!groupId ||
        String(p.groupId) === groupId ||
        practiceGroupIds(data, p.id).includes(groupId)),
  );
  const stages = data.stages
    .filter((s) => practices.some((p) => p.id === s.practiceId))
    .sort((a, b) => Number(a.order) - Number(b.order));
  const stage =
    stages.find((s) => s.id === selectedId) ??
    (practiceId
      ? stages.find((s) => s.practiceId === practiceId)
      : undefined) ??
    stages.find((s) => s.status === "inProgress") ??
    stages[0];
  const practice =
    data.practices.find((p) => p.id === stage?.practiceId) ?? practices[0];
  function navigate(values: Record<string, string>) {
    const search = new URLSearchParams(params.toString());
    for (const [key, value] of Object.entries(values)) {
      if (value) search.set(key, value);
      else search.delete(key);
    }
    router.replace(`/staff/practices?${search}`, { scroll: false });
  }
  const modules = Array.from(
    new Set(data.practices.map((p) => String(p.professionalModule ?? "ПМ"))),
  );
  return (
    <>
      <StaffTitle
        title="Практики"
        actions={
          user.role === "admin" && (
            <button
              className="btn btn-primary"
              onClick={() => setCreatePractice(true)}
            >
              <Plus size={16} />
              Добавить практику
            </button>
          )
        }
      />
      <div className="period-navigation">
        <div role="tablist" aria-label="Профессиональный модуль">
          {modules.map((pm) => (
            <button
              role="tab"
              aria-selected={moduleCode === pm}
              key={pm}
              onClick={() => {
                const p = data.practices.find(
                  (p) => p.professionalModule === pm,
                );
                navigate({ module: pm, kind: practiceKind(p), stageId: "", groupId: "" });
              }}
            >
              {pm}
              {data.stages.some(
                (s) =>
                  s.status === "inProgress" &&
                  data.practices.some(
                    (p) => p.id === s.practiceId && p.professionalModule === pm,
                  ),
              ) && (
                <span
                  className="period-current"
                  title="Есть текущая практика"
                  aria-label="Текущая практика"
                />
              )}
            </button>
          ))}
        </div>
        <div role="tablist" aria-label="Вид практики">
          {types.map((type) => (
            <button
              role="tab"
              aria-selected={kind === type}
              key={type}
              onClick={() => navigate({ kind: type, stageId: "", groupId: "" })}
            >
              {type}
            </button>
          ))}
        </div>
        {groupOptions.length > 1 && (
          <div role="tablist" aria-label="Группа практики">
            {groupOptions.map((id) => (
              <button
                role="tab"
                aria-selected={groupId === id}
                key={id}
                onClick={() => navigate({ groupId: id, stageId: "" })}
              >
                {groupName(data, id)}
              </button>
            ))}
          </div>
        )}
        <div role="tablist" aria-label="Этап практики">
          {stages.map((s) => (
            <button
              role="tab"
              aria-selected={stage?.id === s.id}
              key={s.id}
              onClick={() => navigate({ stageId: s.id })}
            >
              {String(s.code)}
              {s.status === "inProgress" && (
                <span className="period-current" aria-label="Текущий этап" />
              )}
              {s.status === "completed" && <Check size={14} />}
            </button>
          ))}
        </div>
      </div>
      {!data.practices.length && <StaffState empty />}
      {practice && !stage && user.role === "admin" && (
        <button
          className="btn btn-secondary"
          onClick={() => setEditor("stage")}
        >
          <Plus size={16} />
          Добавить первый этап
        </button>
      )}
      {practice && stage && (
        <>
          <PeriodInfo data={data} practice={practice} stage={stage} />
          <PeriodActions practice={practice} stage={stage} />
          {user.role === "admin" && (
            <div className="flex flex-wrap gap-2">
              <button
                className="btn btn-secondary"
                onClick={() => setEditor("stage")}
              >
                <Plus size={16} />
                Добавить этап
              </button>
              <button
                className="btn btn-secondary"
                onClick={() => setEditor("participant")}
              >
                <Plus size={16} />
                Назначить студентов
              </button>
              <Link
                className="btn btn-secondary"
                href={`/staff/practices/${practice.id}?manage=1&tab=stages`}
              >
                Управление этапами
              </Link>
            </div>
          )}
          <Students data={data} practice={practice} stage={stage} />
          <Requirements data={data} stage={stage} />
        </>
      )}
      {editor && (
        <RecordForm
          title={editor === "stage" ? "Новый период практики" : "Назначить студентов"}
          fields={
            editor === "stage"
              ? extraFields.stages
              : [
                  {
                    key: "studentIds",
                    label: "Студенты",
                    reference: "students",
                    type: "multiselect",
                    required: true,
                  },
                  {
                    key: "organizationId",
                    label: "Организация",
                    reference: "organizations",
                    type: "select",
                    required: false,
                  },
                ]
          }
          path={`practices/${practice?.id}/${editor === "stage" ? "stages" : "participants"}`}
          onClose={() => setEditor(null)}
        />
      )}
      {createPractice && (
        <PracticeCreateForm
          data={data}
          onClose={() => setCreatePractice(false)}
        />
      )}
    </>
  );
}

function PeriodInfo({
  data,
  practice,
  stage,
}: {
  data: Workspace;
  practice: Row;
  stage: Row;
}) {
  const user = useStaffUser();
  const [edit, setEdit] = useState(false);
  const participants = data.participants.filter(
    (p) => p.practiceId === practice.id,
  );
  const groups = Array.from(
    new Set(
      [
        practice.groupId,
        ...practiceGroupIds(data, practice.id),
        ...participants.map((p) => p.groupId),
      ].map((id) => groupName(data, id)),
    ),
  );
  const teacher =
    data.teachers.find((t) => t.id === stage.teacherId) ??
    data.teachers.find((t) => t.id === practice.teacherId);
  const practiceTeacher = data.teachers.find((t) => t.id === practice.teacherId);
  const action = useStaffAction();
  const external = Array.from(
    new Set(participants.map((p) => p.externalSupervisorName).filter(Boolean)),
  ).join(", ");
  return (
    <div className="period-information">
      <section className="period-info-block">
        <div className="staff-section-heading">
          <h2>О практике</h2>
          {user.role === "admin" && (
            <button
              className="btn btn-secondary btn-sm"
              onClick={() => setEdit(true)}
            >
              <Pencil size={15} />
              Редактировать практику
            </button>
          )}
        </div>
      <dl className="period-facts">
        {[
          ["Проф. модуль", practice.professionalModule],
          ["Практика", `${practice.code ?? ""} · ${practice.name}`],
          ["Этап", `${stage.code} · ${stage.name}`],
          ["Часы", stage.plannedHours],
          ["Начало", stage.plannedStart],
          ["Окончание", stage.plannedEnd],
        ].map(([label, value]) => (
          <div key={String(label)}>
            <dt>{String(label)}</dt>
            <dd>{text(value)}</dd>
          </div>
        ))}
      </dl>
      </section><section className="period-info-block"><h2>Участники и руководители</h2>
      <dl className="period-facts period-audience">
        {[
          ["Курс", practice.course],
          ["Группы", groups.join(", ") || groupName(data, practice.groupId)],
          [
            "Преподаватель этапа",
            teacher ? displayName(teacher) : "Не назначен",
          ],
          [
            "Руководитель от предприятия",
            String(stage.code).startsWith("УП")
              ? teacher
                ? displayName(teacher)
                : external
              : external || "Не назначен",
          ],
        ].map(([label, value]) => (
          <div key={String(label)}>
            <dt>{String(label)}</dt>
            <dd>
              {label === "Преподаватель этапа" && user.role === "admin" ? (
                <>
                  <select
                  className="input period-teacher-select"
                  aria-label="Преподаватель этапа"
                  title="Меняет преподавателя только для этого этапа"
                  value={String(stage.teacherId ?? "")}
                  disabled={action.busy}
                  onChange={(event) =>
                    void action.run(
                      `practices/${practice.id}/stages/${stage.id}`,
                      { teacherId: event.target.value || null },
                      "PATCH",
                    )
                  }
                >
                  <option value="">
                    Как у практики
                    {practiceTeacher ? ` — ${displayName(practiceTeacher)}` : ""}
                  </option>
                  {data.teachers.map((item) => (
                    <option key={item.id} value={item.id}>
                      {displayName(item)}
                    </option>
                  ))}
                </select>
                <span className="period-teacher-hint">
                  Только для этого этапа
                </span>
                </>
              ) : (
                text(value)
              )}
            </dd>
          </div>
        ))}
      </dl>
      </section>
      {edit && (
        <RecordForm
          title="Редактировать практику"
          path={`practices/${practice.id}`}
          method="PATCH"
          fields={resources.practices.fields}
          initial={{ ...practice, groupIds: practiceGroupIds(data, practice.id) }}
          onClose={() => setEdit(false)}
        />
      )}
    </div>
  );
}

function PeriodActions({
  practice,
  stage,
}: {
  practice: Row;
  stage: Row;
}) {
  const user = useStaffUser();
  const action = useStaffAction();
  const [edit, setEdit] = useState(false);
  const run = (command: string) =>
    void action.run(`stage-periods/${stage.id}/lifecycle`, { action: command });
  return (
    <>
      <section className="period-section">
        <div className="staff-section-heading">
          <h2>Состояние этапа</h2>
          {user.role === "admin" && (
            <button
              className="btn btn-secondary btn-sm"
              onClick={() => setEdit(true)}
            >
              <Pencil size={15} />
              Редактировать этап
            </button>
          )}
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <Pill value={stage.status} />
          {stage.status === "notStarted" && (
            <button
              className="btn btn-primary"
              disabled={action.busy}
              onClick={() => run("start")}
            >
              <Play size={16} />
              Начать этап
            </button>
          )}
          {stage.status === "inProgress" && (
            <button
              className="btn btn-primary"
              disabled={action.busy}
              onClick={() => run("complete")}
            >
              <Check size={16} />
              Завершить этап
            </button>
          )}
          {stage.status === "completed" && (
            <span className="text-[13px] text-muted">Этап завершён.</span>
          )}
        </div>
      </section>
      {edit && (
        <RecordForm
          title="Редактировать этап"
          path={`practices/${practice.id}/stages/${stage.id}`}
          method="PATCH"
          fields={extraFields.stages}
          initial={stage}
          onClose={() => setEdit(false)}
        />
      )}
    </>
  );
}

function Students({
  data,
  practice,
  stage,
}: {
  data: Workspace;
  practice: Row;
  stage: Row;
}) {
  const router = useRouter();
  const [group, setGroup] = useState(""),
    [status, setStatus] = useState(""),
    [sort, setSort] = useState("name"),
    [search, setSearch] = useState("");
  const docs = (p: Row) =>
    data.documents.filter(
      (d) => d.participantId === p.id && d.practiceStageId === stage.id,
    );
  const currentStageName = (p: Row) => {
    const current =
      data.stages.find((s) => s.id === p.currentStageId) ??
      data.stages.find(
        (s) => s.practiceId === p.practiceId && s.status === "inProgress",
      );
    return current ? String(current.code ?? current.name) : "—";
  };
  const complete = (p: Row) => {
    const required = docs(p).filter((d) => d.isRequired);
    return (
      required.length > 0 && required.every((d) => d.status === "accepted")
    );
  };
  const all = data.participants.filter((p) => p.practiceId === practice.id);
  const groups = Array.from(new Set(all.map((p) => String(p.groupId))));
  const people = all
    .filter(
      (p) =>
        (!group || p.groupId === group) &&
        (!search ||
          String(p.studentName)
            .toLocaleLowerCase()
            .includes(search.toLocaleLowerCase())) &&
        (!status || (status === "completed" ? complete(p) : !complete(p))),
    )
    .sort((a, b) =>
      String(
        sort === "group" ? groupName(data, a.groupId) : a.studentName,
      ).localeCompare(
        String(sort === "group" ? groupName(data, b.groupId) : b.studentName),
        "ru",
      ),
    );
  return (
    <section className="period-section">
      <div className="staff-section-heading">
        <h2>Студенты · {people.length}</h2>
      </div>
      <div className="staff-toolbar">
        <input
          className="input period-search"
          placeholder="ФИО студента"
          aria-label="ФИО студента"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <select
          className="input staff-filter"
          aria-label="Группа студентов"
          value={group}
          onChange={(e) => setGroup(e.target.value)}
        >
          <option value="">Все группы</option>
          {groups.map((id) => (
            <option key={id} value={id}>
              {groupName(data, id)}
            </option>
          ))}
        </select>
        <select
          className="input staff-filter"
          aria-label="Выполнение работ"
          value={status}
          onChange={(e) => setStatus(e.target.value)}
        >
          <option value="">Все работы</option>
          <option value="inProgress">В процессе</option>
          <option value="completed">Всё сдано</option>
        </select>
        <select
          className="input staff-filter"
          aria-label="Сортировка студентов"
          value={sort}
          onChange={(e) => setSort(e.target.value)}
        >
          <option value="name">По ФИО</option>
          <option value="group">По группе</option>
        </select>
      </div>
      <div className="period-students">
        {people.map((p) => (
          <div
            key={p.id}
            className="period-student-row period-student-row-link"
            role="link"
            tabIndex={0}
            onClick={() => router.push(`/staff/participants/${p.id}`)}
            onKeyDown={(event) => {
              if (event.key !== "Enter" && event.key !== " ") return;
              event.preventDefault();
              router.push(`/staff/participants/${p.id}`);
            }}
          >
            <StudentPopover participant={p} documents={docs(p)} />
            <span>{groupName(data, p.groupId)}</span>
            <span className="text-[12px] text-muted">
              Этап: {currentStageName(p)}
            </span>
            <Pill value={complete(p) ? "completed" : "inProgress"} />
            <span className="text-[12px] text-muted">
              {docs(p).filter((d) => d.status === "accepted").length} /{" "}
              {docs(p).length}
            </span>
          </div>
        ))}
      </div>
      {!people.length && <StaffState empty />}
    </section>
  );
}

function StudentPopover({
  participant,
  documents,
}: {
  participant: Row;
  documents: Row[];
}) {
  const [position, setPosition] = useState<{ left: number; top: number }>();
  const [hidden, setHidden] = useState(false);

  useEffect(() => {
    if (!position) return;
    const close = () => {
      setPosition(undefined);
      setHidden(true);
    };
    window.addEventListener("scroll", close, true);
    window.addEventListener("resize", close);
    return () => {
      window.removeEventListener("scroll", close, true);
      window.removeEventListener("resize", close);
    };
  }, [position]);

  const openOnce = (event: React.MouseEvent) => {
    const width = 570;
    const estimatedHeight = Math.min(360, 90 + documents.length * 34);
    setHidden(false);
    setPosition({
      left: Math.max(8, Math.min(event.clientX + 16, window.innerWidth - width)),
      top: Math.max(
        8,
        Math.min(event.clientY + 12, window.innerHeight - estimatedHeight - 8),
      ),
    });
  };

  return (
    <div
      className="student-popover-anchor"
      onMouseEnter={openOnce}
      onMouseLeave={() => {
        setPosition(undefined);
        setHidden(false);
      }}
    >
      <span className="staff-row-link">{String(participant.studentName)}</span>
      <div
        className="student-status-popover"
        role="tooltip"
        style={{ ...position, display: hidden ? "none" : undefined }}
      >
        <strong>{String(participant.studentName)}</strong>
        <div className="staff-table-wrap">
          <table className="staff-table student-document-table">
            <thead>
              <tr>
                <th>Документ</th>
                <th>Статус</th>
                <th>Печать</th>
              </tr>
            </thead>
            <tbody>
              {documents.map((d) => {
                const ready = documentReady(d);
                return (
                  <tr
                    key={d.id}
                    className={ready ? "student-doc-ready" : undefined}
                  >
                    <td>{String(d.name)}</td>
                    <td>
                      <Pill value={d.status} />
                    </td>
                    <td>
                      <Pill value={d.printStatus} />
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}

function Requirements({ data, stage }: { data: Workspace; stage: Row }) {
  const [edit, setEdit] = useState(false),
    action = useStaffAction();
  const input = useRef<HTMLInputElement>(null);
  const cache = useQueryClient();
  const { notify } = useToast();
  const [uploading, setUploading] = useState(false);
  const templates = useQuery({
    queryKey: ["staff", "practice-templates"],
    queryFn: () => staffRequest<Row[]>("practice-templates"),
  });
  const stageTemplates = templates.data ?? [];
  return (
    <section className="period-section">
      <div className="staff-section-heading">
        <h2>Комплект документов · {String(stage.code)}</h2>
        <div className="flex flex-wrap gap-2">
          <button
            className="btn btn-secondary"
            disabled={stage.status === "completed"}
            onClick={() => setEdit(true)}
          >
            <Plus size={16} />
            Добавить документ
          </button>
          <button
            className="btn btn-secondary"
            disabled={stage.status === "completed" || uploading}
            onClick={() => input.current?.click()}
          >
            <Upload size={16} />
            {uploading ? "Загрузка…" : "Добавить шаблон"}
          </button>
          <input
            ref={input}
            type="file"
            className="hidden"
            accept=".docx"
            aria-label="Файл шаблона документа"
            onChange={async (event) => {
              const file = event.target.files?.[0];
              event.target.value = "";
              if (!file) return;
              setUploading(true);
              try {
                const form = new FormData();
                form.set("file", file);
                form.set("stageId", String(stage.id));
                await staffRequest("practice-templates", {
                  method: "POST",
                  body: form,
                });
                await cache.invalidateQueries({ queryKey: ["staff"] });
                notify("Шаблон добавлен и доступен студентам.", "success");
              } catch (error) {
                notify((error as Error).message, "error");
              } finally {
                setUploading(false);
              }
            }}
          />
        </div>
      </div>
      <div className="period-requirements">
        {data.requirements
          .filter((r) => r.stageId === stage.id)
          .map((r) => (
            <div key={r.id}>
              <span>{String(r.name)}</span>
              <span className="text-[12px] text-muted">
                {r.isRequired ? "Обязательный" : "Необязательный"} ·{" "}
                {text(r.dueDate)}
              </span>
              <button
                className="icon-btn text-danger"
                aria-label={`Исключить ${r.name}`}
                title="Исключить из комплекта"
                disabled={action.busy || stage.status === "completed"}
                onClick={() =>
                  void action.run(
                    `stage-periods/${stage.id}/requirements/${r.id}`,
                    {},
                    "DELETE",
                  )
                }
              >
                <Trash2 size={15} />
              </button>
            </div>
          ))}
      </div>
      <div className="period-templates">
        <h3 className="text-[13px] font-semibold text-ink">Шаблоны документов</h3>
        {stageTemplates.length === 0 ? (
          <p className="text-[12px] text-muted">Шаблоны пока не загружены.</p>
        ) : (
          stageTemplates.map((template) => (
            <div className="period-template-row" key={template.id}>
              <span>{String(template.name)}</span>
              <a
                className="icon-btn"
                title="Скачать шаблон"
                aria-label={`Скачать ${template.name}`}
                href={staffFileUrl(`shared-templates/${template.id}`)}
                download
              >
                <Download size={16} />
              </a>
            </div>
          ))
        )}
      </div>
      {edit && (
        <RecordForm
          title="Добавить документ в этап"
          path={`stage-periods/${stage.id}/requirements`}
          fields={[
            {
              key: "name",
              label: "Название документа",
              type: "text",
              required: true,
            },
            { key: "dueDate", label: "Срок сдачи", type: "date" },
            { key: "isRequired", label: "Обязательный", type: "checkbox" },
          ]}
          initial={{ dueDate: stage.plannedEnd, isRequired: true }}
          onClose={() => setEdit(false)}
        />
      )}
    </section>
  );
}

function PracticeCreateForm({
  data,
  onClose,
}: {
  data: Workspace;
  onClose: () => void;
}) {
  const lookups = useLookups();
  const cache = useQueryClient();
  const router = useRouter();
  const { notify } = useToast();
  const modules = lookups.data?.["professional-modules"] ?? [];
  const [name, setName] = useState("");
  const [moduleId, setModuleId] = useState(String(modules[0]?.id ?? ""));
  const [typeId, setTypeId] = useState(String(data.practiceTypes[0]?.id ?? ""));
  const [teacherId, setTeacherId] = useState("");
  const [groupIds, setGroupIds] = useState<string[]>([]);
  const [studentIds, setStudentIds] = useState<string[]>([]);
  const [hours, setHours] = useState("");
  const [startDate, setStartDate] = useState("");
  const [endDate, setEndDate] = useState("");
  const [stageNumber, setStageNumber] = useState("");
  const [stageHours, setStageHours] = useState("");
  const [stageTeacherId, setStageTeacherId] = useState("");
  const [stageStart, setStageStart] = useState("");
  const [stageEnd, setStageEnd] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!moduleId && modules[0]) setModuleId(String(modules[0].id));
  }, [moduleId, modules]);
  useEffect(() => {
    if (!typeId && data.practiceTypes[0])
      setTypeId(String(data.practiceTypes[0].id));
  }, [data.practiceTypes, typeId]);

  const module = modules.find((item) => item.id === moduleId);
  const type = data.practiceTypes.find((item) => item.id === typeId);
  const prefix =
    String(type?.code ?? "").trim() ||
    (String(type?.name ?? "").toLocaleLowerCase().includes("преддиплом")
      ? "ПД"
      : String(type?.name ?? "").toLocaleLowerCase().includes("производ")
        ? "ПП"
        : "УП");
  const moduleNumber = String(module?.code ?? "").match(/\d+/)?.[0] ?? "01";
  const practiceCode = `${prefix}${moduleNumber.padStart(2, "0")}`;
  const stageCode = stageNumber
    ? `${practiceCode}.${String(Number(stageNumber)).padStart(2, "0")}`
    : "";

  async function submit() {
    if (!name.trim()) return setError("Укажите название практики.");
    if (!moduleId) return setError("Выберите профессиональный модуль.");
    if (!typeId) return setError("Выберите вид практики.");
    if (startDate && endDate && endDate < startDate)
      return setError("Дата окончания не может быть раньше даты начала.");
    setBusy(true);
    setError("");
    const payload: Record<string, unknown> = {
      name: name.trim(),
      professionalModuleId: moduleId,
      practiceTypeId: typeId,
      groupIds,
      studentIds,
    };
    if (teacherId) payload.teacherId = teacherId;
    if (hours) payload.hours = Number(hours);
    if (startDate) payload.startDate = startDate;
    if (endDate) payload.endDate = endDate;
    if (stageNumber) {
      payload.stages = [
        {
          number: Number(stageNumber),
          plannedHours: stageHours ? Number(stageHours) : undefined,
          plannedStart: stageStart || startDate || undefined,
          plannedEnd: stageEnd || endDate || undefined,
          teacherId: stageTeacherId || undefined,
          groupIds,
        },
      ];
    }
    try {
      const created = await staffRequest<{ practice: Row }>("practices", {
        method: "POST",
        body: JSON.stringify(payload),
      });
      await cache.invalidateQueries({ queryKey: ["staff"] });
      notify("Практика создана.", "success");
      onClose();
      if (created?.practice?.id)
        router.push(`/staff/practices/${created.practice.id}`);
    } catch (reason) {
      setError((reason as Error).message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal title="Новая практика" onClose={onClose}>
      <form
        onSubmit={(event) => {
          event.preventDefault();
          void submit();
        }}
        className="staff-form-grid"
      >
        <label className="staff-field wide">
          Название практики *
          <input
            className="input"
            required
            value={name}
            onChange={(event) => setName(event.target.value)}
            placeholder="Разработка программных модулей"
          />
        </label>
        <label className="staff-field">
          Профессиональный модуль *
          <select
            className="input"
            required
            value={moduleId}
            onChange={(event) => setModuleId(event.target.value)}
          >
            <option value="">Выберите ПМ</option>
            {modules.map((item) => (
              <option key={item.id} value={item.id}>
                {String(item.code)} · {String(item.name)}
              </option>
            ))}
          </select>
        </label>
        <label className="staff-field">
          Вид практики *
          <select
            className="input"
            required
            value={typeId}
            onChange={(event) => setTypeId(event.target.value)}
          >
            <option value="">Выберите вид</option>
            {data.practiceTypes.map((item) => (
              <option key={item.id} value={item.id}>
                {String(item.code ?? "")} · {String(item.name)}
              </option>
            ))}
          </select>
        </label>
        <div className="staff-field wide practice-code-preview">
          Код практики: <strong>{practiceCode}</strong>
          {stageCode && (
            <span>
              {" "}
              · первый этап: <strong>{stageCode}</strong>
            </span>
          )}
        </div>
        <label className="staff-field">
          Руководитель практики
          <select
            className="input"
            value={teacherId}
            onChange={(event) => setTeacherId(event.target.value)}
          >
            <option value="">Не назначен</option>
            {data.teachers.map((teacher) => (
              <option key={teacher.id} value={teacher.id}>
                {displayName(teacher)}
              </option>
            ))}
          </select>
        </label>
        <label className="staff-field">
          Часы
          <input
            className="input"
            type="number"
            min={0}
            value={hours}
            onChange={(event) => setHours(event.target.value)}
          />
        </label>
        <label className="staff-field">
          Начало
          <input
            className="input"
            type="date"
            value={startDate}
            onChange={(event) => setStartDate(event.target.value)}
          />
        </label>
        <label className="staff-field">
          Окончание
          <input
            className="input"
            type="date"
            value={endDate}
            onChange={(event) => setEndDate(event.target.value)}
          />
        </label>
        <fieldset className="staff-field wide">
          <legend>Группы практики</legend>
          <MultiSelect
            options={data.groups}
            value={groupIds}
            onChange={setGroupIds}
            placeholder="Выберите группы"
          />
        </fieldset>
        <fieldset className="staff-field wide">
          <legend>Отдельные студенты</legend>
          <MultiSelect
            options={lookups.data?.students ?? []}
            value={studentIds}
            onChange={setStudentIds}
            placeholder="Выберите студентов"
          />
        </fieldset>
        <div className="staff-field wide practice-stage-create">
          <strong>Первый этап практики</strong>
          <span className="text-[12px] text-muted">
            Необязательно. Номер этапа формирует код автоматически.
          </span>
        </div>
        <label className="staff-field">
          Номер этапа
          <input
            className="input"
            type="number"
            min={1}
            value={stageNumber}
            onChange={(event) => setStageNumber(event.target.value)}
            placeholder="1"
          />
        </label>
        <label className="staff-field">
          Часы этапа
          <input
            className="input"
            type="number"
            min={0}
            value={stageHours}
            onChange={(event) => setStageHours(event.target.value)}
          />
        </label>
        <label className="staff-field">
          Начало этапа
          <input
            className="input"
            type="date"
            value={stageStart}
            onChange={(event) => setStageStart(event.target.value)}
          />
        </label>
        <label className="staff-field">
          Окончание этапа
          <input
            className="input"
            type="date"
            value={stageEnd}
            onChange={(event) => setStageEnd(event.target.value)}
          />
        </label>
        <label className="staff-field">
          Преподаватель этапа
          <select
            className="input"
            value={stageTeacherId}
            onChange={(event) => setStageTeacherId(event.target.value)}
          >
            <option value="">Как у практики</option>
            {data.teachers.map((teacher) => (
              <option key={teacher.id} value={teacher.id}>
                {displayName(teacher)}
              </option>
            ))}
          </select>
        </label>
        {error && (
          <div className="staff-field wide text-danger" role="alert">
            {error}
          </div>
        )}
        <div className="staff-field wide flex justify-end gap-2">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={onClose}
            disabled={busy}
          >
            Отмена
          </button>
          <button className="btn btn-primary" disabled={busy}>
            <Plus size={16} />
            {busy ? "Создание…" : "Создать практику"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
