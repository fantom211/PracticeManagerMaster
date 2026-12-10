"use client";

import Link from "next/link";
import { useParams, useSearchParams } from "next/navigation";
import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import {
  ArrowUpRight,
  BookOpen,
  BriefcaseBusiness,
  ChevronDown,
  ChevronRight,
  Download,
  FileCheck2,
  GraduationCap,
  Pencil,
  Plus,
  Save,
  ShieldCheck,
  Trash2,
  Users,
} from "lucide-react";
import {
  collegeTypes,
  displayName,
  resources,
  statusLabels,
  text,
  type Row,
} from "@/lib/staff/model";
import { staffFileUrl, staffRequest, toPage } from "@/lib/staff/client";
import { useStaffUser } from "./StaffShell";
import {
  Cell,
  Modal,
  RecordForm,
  ResourceList,
  StaffState,
  StaffTable,
  StaffTitle,
  useLookups,
} from "./StaffUI";
import { StaffDetail } from "./StaffDetail";
import { PracticeWorkspace } from "./PracticeWorkspace";
import { DocumentsWorkspace } from "./DocumentsWorkspace";
import { ContractsWorkspace } from "./ContractsWorkspace";

export function StaffScreen() {
  const params = useParams<{ section: string; segments?: string[] }>();
  const search = useSearchParams();
  const section = params.section,
    id = params.segments?.[0];
  const user = useStaffUser();
  if (section === "practices" && search.get("manage") !== "1")
    return <PracticeWorkspace practiceId={id} />;
  if (section === "documents" && !id)
    return <DocumentsWorkspace key={search.toString()} />;
  if (section === "dashboard") return <Dashboard />;
  if (section === "catalogs") return <Catalogs />;
  if (section === "reports") return <Reports />;
  if (section === "contracts" && !id) return <ContractsWorkspace />;
  if (section === "groups" && !id)
    return user.role === "admin" ? (
      <Groups />
    ) : (
      <StaffState error={new Error("Недостаточно прав.")} />
    );
  if (section === "settings")
    return user.role === "admin" ? (
      <Settings />
    ) : (
      <StaffState error={new Error("Недостаточно прав.")} />
    );
  if (section === "profile") return <Profile />;
  if (id)
    return <StaffDetail key={`${section}:${id}`} resource={section} id={id} />;
  return (
    <ResourceList key={`${section}:${search.toString()}`} resource={section} />
  );
}

function Dashboard() {
  const user = useStaffUser();
  const [allDeadlines, setAllDeadlines] = useState(false);
  const q = useQuery({
    queryKey: ["staff", "dashboard"],
    queryFn: () =>
      staffRequest<{
        practices: Row[];
        participants: number;
        reviewQueue: Row[];
        returned: number;
        missingPlacements: Row[];
        deadlines: Row[];
      }>("dashboard"),
  });
  const lookups = useLookups();
  return (
    <>
      <StaffTitle
        title={
          user.role === "admin" ? "Учебная часть" : "Кабинет преподавателя"
        }
        subtitle={new Date().toLocaleDateString("ru-RU", {
          day: "numeric",
          month: "long",
          year: "numeric",
        })}
      />
      <StaffState loading={q.isPending} error={q.error} />
      {q.data && (
        <>
          <div className="staff-stat-grid">
            {[
              {
                label: "Текущие практики",
                value: q.data.practices.filter((p) => p.status === "inProgress")
                  .length,
                icon: BriefcaseBusiness,
                href: "practices?status=active",
                tone: "blue",
              },
              {
                label: "Студенты на практике",
                value: q.data.participants,
                icon: GraduationCap,
                href: "practices",
                tone: "green",
              },
              {
                label: "Ожидают проверки",
                value: q.data.reviewQueue.length,
                icon: FileCheck2,
                href: "documents?status=submitted",
                tone: "amber",
              },
              {
                label:
                  user.role === "admin"
                    ? "Без места практики"
                    : "Возвращено на доработку",
                value:
                  user.role === "admin"
                    ? q.data.missingPlacements.length
                    : q.data.returned,
                icon: ShieldCheck,
                href:
                  user.role === "admin"
                    ? "practices"
                    : "documents?status=returned",
                tone: "red",
              },
            ]
              .filter((_, index) => user.role === "admin" || index < 2)
              .map(({ label, value, icon: Icon, href, tone }) => (
                <Link
                  key={label}
                  href={`/staff/${href}`}
                  className="staff-stat"
                >
                  <span className={`staff-stat-icon ${tone}`}>
                    <Icon size={20} />
                  </span>
                  <span>
                    <strong>{value}</strong>
                    <span>{label}</span>
                  </span>
                  <ArrowUpRight size={15} className="ml-auto text-muted" />
                </Link>
              ))}
          </div>
          <section className="staff-section">
            <div className="staff-section-heading">
              <h2>Текущие практики</h2>
              <Link className="staff-inline-link" href="/staff/practices">
                Все практики
                <ArrowUpRight size={14} />
              </Link>
            </div>
            <StaffTable
              rows={q.data.practices.filter((p) => p.status === "inProgress")}
              columns={["name", "groupId", "startDate", "endDate", "status"]}
              href={(p) => `/staff/practices/${p.practiceId}?stageId=${p.id}`}
            />
          </section>
          <div className="staff-dashboard-columns">
            <section className="staff-section">
              <div className="staff-section-heading">
                <h2>Требуют проверки</h2>
                <Link
                  href="/staff/documents?status=submitted"
                  className="staff-inline-link"
                >
                  Все документы
                  <ArrowUpRight size={14} />
                </Link>
              </div>
              {q.data.reviewQueue.length ? (
                q.data.reviewQueue.map((doc) => (
                  <Link
                    key={doc.id}
                    href={`/staff/documents/${doc.id}`}
                    className="staff-queue-row"
                  >
                    <span className="staff-file-icon">
                      <FileCheck2 size={19} />
                    </span>
                    <span className="min-w-0 flex-1">
                      <strong>{String(doc.name)}</strong>
                      <span className="block text-[12px] text-muted">
                        <Cell
                          field="participantId"
                          value={doc.participantId}
                          lookups={lookups.data}
                        />
                      </span>
                    </span>
                    <ArrowUpRight size={16} />
                  </Link>
                ))
              ) : (
                <StaffState empty />
              )}
            </section>
            <section className="staff-section">
              <div className="staff-section-heading">
                <h2>Ближайшие сроки</h2>
                <Link className="staff-inline-link" href="/staff/documents">
                  Все документы
                  <ArrowUpRight size={14} />
                </Link>
              </div>
              {(() => {
                const today = new Date().toLocaleDateString("en-CA");
                const deadlines = [...q.data.deadlines].sort((a, b) => {
                  const aOverdue = String(a.dueDate) < today ? 0 : 1;
                  const bOverdue = String(b.dueDate) < today ? 0 : 1;
                  if (aOverdue !== bOverdue) return aOverdue - bOverdue;
                  return String(a.dueDate).localeCompare(String(b.dueDate));
                });
                const visible = allDeadlines ? deadlines : deadlines.slice(0, 5);
                const tone = (dueDate: unknown) => {
                  const due = String(dueDate ?? "");
                  if (!due) return "";
                  const days = Math.ceil(
                    (new Date(due).getTime() - new Date(today).getTime()) /
                      86400000,
                  );
                  if (days < 0) return "is-overdue";
                  if (days <= 3) return "is-critical";
                  if (days <= 7) return "is-warning";
                  return "";
                };
                return (
                  <>
                    {visible.map((task) => {
                      const rowTone = tone(task.dueDate);
                      return (
                      <Link
                        key={task.id}
                        href={`/staff/documents/${task.id}`}
                        className={`staff-deadline-row ${rowTone}`}
                      >
                        <span className={`staff-deadline-date ${rowTone}`}>
                          {text(task.dueDate)}
                          {rowTone === "is-overdue" && (
                            <span className="block text-danger">Просрочено</span>
                          )}
                          {rowTone === "is-critical" && (
                            <span className="block staff-deadline-hot">Срочно</span>
                          )}
                          {rowTone === "is-warning" && (
                            <span className="block staff-deadline-warm">Скоро</span>
                          )}
                        </span>
                        <span className="min-w-0">
                          <strong>{String(task.name)}</strong>
                          <span className="block text-[12px] text-muted">
                            <Cell
                              field="participantId"
                              value={task.participantId}
                              lookups={lookups.data}
                            />
                          </span>
                        </span>
                      </Link>
                      );
                    })}
                    {deadlines.length > 5 && (
                      <button
                        type="button"
                        className="staff-deadline-toggle"
                        aria-expanded={allDeadlines}
                        onClick={() => setAllDeadlines((value) => !value)}
                      >
                        <ChevronDown
                          size={16}
                          style={{
                            transform: allDeadlines
                              ? "rotate(180deg)"
                              : undefined,
                          }}
                        />
                        {allDeadlines
                          ? "Свернуть"
                          : `Показать все (${deadlines.length})`}
                      </button>
                    )}
                  </>
                );
              })()}
            </section>
          </div>
        </>
      )}
    </>
  );
}

function Catalogs() {
  const user = useStaffUser();
  if (user.role !== "admin")
    return <StaffState error={new Error("Раздел доступен учебной части.")} />;
  return (
    <>
      <StaffTitle title="Справочники" />
      <div className="staff-catalog-grid">
        {[
          "specialties",
          "professional-modules",
          "practice-types",
          "document-types",
          "practice-catalog",
          "document-requirements",
        ].map((resource) => (
          <Link
            key={resource}
            href={`/staff/${resource}`}
            className="staff-catalog-item"
          >
            <BookOpen size={21} className="text-primary" />
            <span>{resources[resource].title}</span>
            <ArrowUpRight size={17} />
          </Link>
        ))}
      </div>
    </>
  );
}

function Reports() {
  const [report, setReport] = useState("practices");
  const q = useQuery({
    queryKey: ["staff", "reports", report],
    queryFn: async () => toPage(await staffRequest(`reports/${report}`)),
  });
  return (
    <>
      <StaffTitle
        title="Отчёты"
        actions={
          <a
            className="btn btn-secondary"
            href={staffFileUrl(`reports/${report}/export`)}
            download
          >
            <Download size={16} />
            Выгрузить XLSX
          </a>
        }
      />
      <div className="staff-toolbar">
        <select
          className="input staff-report-select"
          aria-label="Тип отчёта"
          value={report}
          onChange={(e) => setReport(e.target.value)}
        >
          {[
            ["practices", "Практики"],
            ["students", "Студенты"],
            ["documents", "Документы"],
            ["organizations", "Организации"],
            ["summary", "Общая сводка"],
          ].map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </select>
      </div>
      <StaffState
        loading={q.isPending}
        error={q.error}
        empty={q.data?.items.length === 0}
      />
      {q.data && (
        <StaffTable
          rows={q.data.items}
          columns={
            q.data.items.length > 0
              ? Object.keys(q.data.items[0])
              : ["Нет данных"]
          }
        />
      )}
    </>
  );
}

function Groups() {
  const [search, setSearch] = useState("");
  const [expanded, setExpanded] = useState<string[]>([]);
  const [createOpen, setCreateOpen] = useState(false);
  const [addStudentsTo, setAddStudentsTo] = useState<Row | null>(null);
  const groups = useQuery({
    queryKey: ["staff", "groups"],
    queryFn: async () =>
      toPage(await staffRequest("groups?pageSize=200")).items,
  });
  const students = useQuery({
    queryKey: ["staff", "groups", "students"],
    queryFn: async () =>
      toPage(await staffRequest("students?pageSize=500")).items,
  });
  const lookups = useLookups();
  const studentsOf = (groupId: string) =>
    (students.data ?? [])
      .filter((student) => student.groupId === groupId)
      .sort((a, b) => displayName(a).localeCompare(displayName(b), "ru"));
  const peopleOf = (groupId: string) =>
    studentsOf(groupId).filter(
      (student) =>
        !search ||
        displayName(student)
          .toLocaleLowerCase()
          .includes(search.toLocaleLowerCase()),
    );
  const rows = (groups.data ?? []).filter((group) => {
    if (!search) return true;
    if (
      String(group.name)
        .toLocaleLowerCase()
        .includes(search.toLocaleLowerCase())
    )
      return true;
    return peopleOf(group.id).length > 0;
  });
  return (
    <>
      <StaffTitle
        title="Группы"
        actions={
          <button className="btn btn-primary" onClick={() => setCreateOpen(true)}>
            <Plus size={16} />
            Создать группу
          </button>
        }
      />
      <div className="staff-toolbar">
        <input
          className="input period-search"
          aria-label="Поиск по группам и студентам"
          placeholder="Группа или ФИО студента"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
        />
      </div>
      <StaffState
        loading={groups.isPending || students.isPending}
        error={groups.error ?? students.error}
        empty={!rows.length}
      />
      <div className="group-list">
        {rows.map((group) => {
          const groupMatches =
            !search ||
            String(group.name)
              .toLocaleLowerCase()
              .includes(search.toLocaleLowerCase());
          const people = groupMatches ? studentsOf(group.id) : peopleOf(group.id);
          const open = expanded.includes(group.id) || Boolean(search);
          const specialty = lookups.data?.specialties?.find(
            (item) => item.id === group.specialtyId,
          );
          return (
            <section className="group-card" key={group.id}>
              <button
                type="button"
                className="group-card-head"
                aria-expanded={open}
                onClick={() =>
                  setExpanded((ids) =>
                    ids.includes(group.id)
                      ? ids.filter((id) => id !== group.id)
                      : [...ids, group.id],
                  )
                }
              >
                <span className="group-card-icon">
                  <Users size={18} />
                </span>
                <span className="group-card-title">
                  <strong>{String(group.name)}</strong>
                  <span className="text-[12px] text-muted">
                    {specialty ? displayName(specialty) : "Специальность"} ·{" "}
                    {String(group.admissionYear)}–{String(group.graduationYear)}
                  </span>
                </span>
                <span className="group-card-count">
                  {people.length}{" "}
                  {people.length === 1
                    ? "студент"
                    : people.length > 1 && people.length < 5
                      ? "студента"
                      : "студентов"}
                </span>
                {open ? <ChevronDown size={18} /> : <ChevronRight size={18} />}
              </button>
              {open && (
                <div className="group-students">
                  <div className="group-students-actions">
                    <button
                      type="button"
                      className="btn btn-secondary btn-sm"
                      onClick={() => setAddStudentsTo(group)}
                    >
                      <Plus size={15} />
                      Добавить студентов
                    </button>
                  </div>
                  {people.length ? (
                    people.map((student) => (
                      <Link
                        key={student.id}
                        className="group-student-row"
                        href={`/staff/students/${student.id}`}
                      >
                        <span className="group-student-name">
                          {displayName(student)}
                        </span>
                        <span className="text-[12px] text-muted">
                          {String(student.studentNumber ?? "—")}
                        </span>
                        <span className="text-[12px] text-muted">
                          {String(student.email ?? "")}
                        </span>
                        <ArrowUpRight size={15} />
                      </Link>
                    ))
                  ) : (
                    <p className="group-students-empty">Студентов нет.</p>
                  )}
                </div>
              )}
            </section>
          );
        })}
      </div>
      {createOpen && (
        <RecordForm
          title="Создать группу"
          path="groups"
          fields={[
            { key: "name", label: "Название группы", required: true },
            {
              key: "specialtyId",
              label: "Специальность",
              reference: "specialties",
              type: "select",
              required: true,
            },
            {
              key: "admissionYear",
              label: "Год набора",
              type: "number",
              required: true,
            },
            {
              key: "graduationYear",
              label: "Год выпуска",
              type: "number",
            },
            { key: "educationForm", label: "Форма обучения" },
          ]}
          onClose={() => setCreateOpen(false)}
        />
      )}
      {addStudentsTo && (
        <RecordForm
          title={`Добавить студентов · ${String(addStudentsTo.name)}`}
          path={`groups/${addStudentsTo.id}/students`}
          fields={[
            {
              key: "studentIds",
              label: "Студенты",
              type: "multiselect",
              reference: "students",
              required: true,
            },
          ]}
          onClose={() => setAddStudentsTo(null)}
        />
      )}
    </>
  );
}

function Settings() {
  const q = useQuery({
    queryKey: ["staff", "settings"],
    queryFn: () => staffRequest<Row>("settings/college"),
  });
  const [edit, setEdit] = useState(false);
  return (
    <>
      <StaffTitle
        title="Настройки колледжа"
        actions={
          <button
            className="btn btn-primary"
            onClick={() => setEdit(true)}
            disabled={!q.data}
          >
            <Pencil size={16} />
            Изменить
          </button>
        }
      />
      <StaffState loading={q.isPending} error={q.error} />
      {q.data && (
        <>
          <section className="staff-section">
            <dl className="staff-facts staff-facts-grid">
              {[
                ["fullName", "Полное название"],
                ["shortName", "Краткое название"],
                ["collegeType", "Тип колледжа"],
                ["city", "Город"],
                ["legalAddress", "Адрес"],
                ["directorFullName", "Руководитель"],
                ["phone", "Телефон"],
                ["email", "Email"],
              ].map(([key, label]) => (
                <div key={key}>
                  <dt>{label}</dt>
                  <dd>{text(q.data?.[key])}</dd>
                </div>
              ))}
            </dl>
          </section>
          <CollegesEditor settings={q.data} />
        </>
      )}
      {edit && q.data && (
        <RecordForm
          title="Настройки колледжа"
          path="settings/college"
          method="PATCH"
          initial={q.data}
          fields={[
            { key: "fullName", label: "Полное название", required: true },
            { key: "shortName", label: "Краткое название" },
            {
              key: "collegeType",
              label: "Тип колледжа",
              type: "select",
              options: collegeTypes,
            },
            { key: "city", label: "Город" },
            { key: "legalAddress", label: "Адрес" },
            { key: "directorFullName", label: "Руководитель" },
            { key: "phone", label: "Телефон" },
            { key: "email", label: "Email", type: "email" },
          ]}
          onClose={() => setEdit(false)}
        />
      )}
    </>
  );
}

function CollegesEditor({ settings }: { settings: Row }) {
  const cache = useQueryClient();
  const [editor, setEditor] = useState<Row | "new" | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const colleges = Array.isArray(settings.colleges)
    ? (settings.colleges as Row[])
    : [];
  async function persist(next: Row[]) {
    setBusy(true);
    setError(null);
    try {
      await staffRequest("settings/college", {
        method: "PATCH",
        body: JSON.stringify({ colleges: next }),
      });
      await cache.invalidateQueries({ queryKey: ["staff", "settings"] });
      setEditor(null);
    } catch (reason) {
      setError((reason as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <section className="staff-section">
      <div className="staff-section-heading">
        <h2>Колледжи</h2>
        <button
          className="btn btn-primary"
          onClick={() => {
            setError(null);
            setEditor("new");
          }}
        >
          <Plus size={16} />
          Добавить колледж
        </button>
      </div>
      <p className="text-[13px] text-muted">
        Основной колледж указан выше. Здесь можно добавить другие колледжи и их
        типы.
      </p>
      <StaffState empty={colleges.length === 0} />
      <div className="college-list">
        {colleges.map((college) => (
          <article className="college-card" key={college.id}>
            <div className="min-w-0">
              <strong>{String(college.shortName || college.fullName)}</strong>
              <p className="text-[12px] text-muted">
                {String(college.collegeType ?? "Колледж")} ·{" "}
                {String(college.city ?? "—")}
              </p>
              <p className="mt-1 text-[13px]">{String(college.fullName)}</p>
              <p className="text-[12px] text-muted">
                {[college.legalAddress, college.phone, college.email]
                  .filter(Boolean)
                  .join(" · ")}
              </p>
            </div>
            <div className="flex gap-1">
              <button
                className="icon-btn"
                title="Изменить колледж"
                aria-label="Изменить колледж"
                onClick={() => {
                  setError(null);
                  setEditor(college);
                }}
              >
                <Pencil size={16} />
              </button>
              <button
                className="icon-btn text-danger"
                title="Удалить колледж"
                aria-label="Удалить колледж"
                disabled={busy}
                onClick={() => {
                  if (
                    window.confirm(
                      `Удалить колледж «${String(college.fullName)}»?`,
                    )
                  )
                    void persist(colleges.filter((row) => row.id !== college.id));
                }}
              >
                <Trash2 size={16} />
              </button>
            </div>
          </article>
        ))}
      </div>
      {error && (
        <p role="alert" className="staff-form-error">
          {error}
        </p>
      )}
      {editor && (
        <CollegeForm
          row={editor === "new" ? undefined : editor}
          busy={busy}
          onClose={() => setEditor(null)}
          onSave={(row) =>
            persist(
              editor === "new"
                ? [...colleges, row]
                : colleges.map((item) => (item.id === row.id ? row : item)),
            )
          }
        />
      )}
    </section>
  );
}

function CollegeForm({
  row,
  busy,
  onClose,
  onSave,
}: {
  row?: Row;
  busy: boolean;
  onClose: () => void;
  onSave: (row: Row) => void;
}) {
  const [values, setValues] = useState<Record<string, string>>({
    fullName: String(row?.fullName ?? ""),
    shortName: String(row?.shortName ?? ""),
    collegeType: String(row?.collegeType ?? collegeTypes[0]),
    city: String(row?.city ?? ""),
    legalAddress: String(row?.legalAddress ?? ""),
    phone: String(row?.phone ?? ""),
    email: String(row?.email ?? ""),
  });
  const change = (key: string, value: string) =>
    setValues((current) => ({ ...current, [key]: value }));
  return (
    <Modal
      title={row ? "Изменить колледж" : "Новый колледж"}
      onClose={onClose}
    >
      <form
        onSubmit={(event) => {
          event.preventDefault();
          onSave({
            ...row,
            ...values,
            id: row?.id ?? `college-${Date.now()}`,
          } as Row);
        }}
      >
        <div className="staff-form-grid">
          <label className="staff-field wide">
            <span>Полное название</span>
            <input
              className="input"
              required
              value={values.fullName}
              onChange={(event) => change("fullName", event.target.value)}
            />
          </label>
          <label className="staff-field">
            <span>Краткое название</span>
            <input
              className="input"
              value={values.shortName}
              onChange={(event) => change("shortName", event.target.value)}
            />
          </label>
          <label className="staff-field">
            <span>Тип колледжа</span>
            <select
              className="input"
              value={values.collegeType}
              onChange={(event) => change("collegeType", event.target.value)}
            >
              {collegeTypes.map((type) => (
                <option key={type} value={type}>
                  {type}
                </option>
              ))}
            </select>
          </label>
          <label className="staff-field">
            <span>Город</span>
            <input
              className="input"
              value={values.city}
              onChange={(event) => change("city", event.target.value)}
            />
          </label>
          <label className="staff-field">
            <span>Адрес</span>
            <input
              className="input"
              value={values.legalAddress}
              onChange={(event) => change("legalAddress", event.target.value)}
            />
          </label>
          <label className="staff-field">
            <span>Телефон</span>
            <input
              className="input"
              value={values.phone}
              onChange={(event) => change("phone", event.target.value)}
            />
          </label>
          <label className="staff-field">
            <span>Email</span>
            <input
              className="input"
              type="email"
              value={values.email}
              onChange={(event) => change("email", event.target.value)}
            />
          </label>
        </div>
        <div className="staff-modal-footer">
          <button
            type="button"
            className="btn btn-secondary"
            disabled={busy}
            onClick={onClose}
          >
            Отмена
          </button>
          <button className="btn btn-primary" disabled={busy}>
            {busy ? "Сохранение…" : "Сохранить"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

function Profile() {
  const user = useStaffUser();
  const [edit, setEdit] = useState(false);
  return (
    <>
      <StaffTitle title="Профиль" />
      <section className="staff-section">
        <div className="flex items-center gap-4">
          <span className="avatar h-14 w-14 text-[18px]">
            {user.displayName
              .split(" ")
              .slice(0, 2)
              .map((p) => p[0])
              .join("")}
          </span>
          <div>
            <h2 className="text-[20px] font-semibold">{user.displayName}</h2>
            <span className="text-muted">{statusLabels[user.role]}</span>
          </div>
        </div>
        <dl className="staff-facts mt-6">
          <div>
            <dt>Email</dt>
            <dd>{user.email}</dd>
          </div>
        </dl>
        <button
          className="btn btn-secondary mt-5"
          onClick={() => setEdit(true)}
        >
          <Save size={16} />
          Изменить пароль
        </button>
      </section>
      {edit && (
        <RecordForm
          title="Изменение пароля"
          path="auth/change-password"
          fields={[
            {
              key: "currentPassword",
              label: "Текущий пароль",
              type: "password",
              required: true,
            },
            {
              key: "newPassword",
              label: "Новый пароль",
              type: "password",
              required: true,
            },
          ]}
          onClose={() => setEdit(false)}
        />
      )}
    </>
  );
}
