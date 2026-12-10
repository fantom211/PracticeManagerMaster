"use client";

import {
  useEffect,
  useRef,
  useState,
  type FormEvent,
  type ReactNode,
} from "react";
import Link from "next/link";
import { useSearchParams, useRouter } from "next/navigation";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Check,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  Download,
  Pencil,
  Plus,
  Search,
  Trash2,
  Upload,
  X,
} from "lucide-react";
import { useToast } from "@/components/ToastProvider";
import {
  columnLabels,
  displayName,
  resources,
  statusLabels,
  text,
  type Field,
  type Row,
  type Value,
} from "@/lib/staff/model";
import {
  staffFileUrl,
  staffRequest,
  staffWrite,
  toPage,
} from "@/lib/staff/client";
import { useStaffUser } from "./StaffShell";
import { CreateTaskButton } from "./TaskComposer";

export function StaffTitle({
  title,
  subtitle,
  actions,
}: {
  title: string;
  subtitle?: string;
  actions?: ReactNode;
}) {
  return (
    <div className="staff-page-heading">
      <div className="min-w-0">
        <h1>{title}</h1>
        {subtitle && <p>{subtitle}</p>}
      </div>
      {actions && (
        <div className="flex flex-wrap items-center gap-2">{actions}</div>
      )}
    </div>
  );
}
export function StaffState({
  loading,
  error,
  empty,
}: {
  loading?: boolean;
  error?: Error | null;
  empty?: boolean;
}) {
  if (loading)
    return (
      <div className="staff-loading" aria-label="Загрузка">
        <div className="skeleton h-10 w-full" />
        <div className="skeleton h-10 w-full" />
        <div className="skeleton h-10 w-full" />
      </div>
    );
  if (error)
    return (
      <div className="staff-empty" role="alert">
        <h2>Не удалось загрузить данные</h2>
        <p>{error.message}</p>
      </div>
    );
  if (empty)
    return (
      <div className="staff-empty">
        <h2>Записей пока нет</h2>
      </div>
    );
  return null;
}
export function Pill({ value }: { value: Value | undefined }) {
  const status = String(value ?? "");
  const tone = ["accepted", "completed", "active", "passed"].includes(status)
    ? "success"
    : ["returned", "failed", "cancelled", "terminated"].includes(status)
      ? "danger"
      : ["submitted", "onApproval", "expired"].includes(status)
        ? "warning"
        : "neutral";
  return (
    <span className={`pill pill-${tone}`}>
      <span className="pill-dot" />
      {statusLabels[status] ?? text(value)}
    </span>
  );
}
export function useLookups() {
  return useQuery({
    queryKey: ["staff", "lookups"],
    queryFn: () => staffRequest<Record<string, Row[]>>("lookups"),
    staleTime: 15000,
  });
}
const references: Record<string, string> = {
  groupId: "groups",
  specialtyId: "specialties",
  teacherId: "teachers",
  organizationId: "organizations",
  studentId: "students",
  participantId: "participants",
  practiceId: "practices",
  professionalModuleId: "professional-modules",
  practiceTypeId: "practice-types",
  documentTypeId: "document-types",
};
const additionalLabels: Record<string, string> = {
  students: "Студенты",
  accepted: "Принято",
  submitted: "На проверке",
  outstanding: "Не сдано",
  assessedAt: "Дата оценки",
};
export function Cell({
  field,
  value,
  lookups,
}: {
  field: string;
  value: Value | undefined;
  lookups?: Record<string, Row[]>;
}) {
  if (field === "status" || field === "printStatus" || field === "result")
    return <Pill value={value} />;
  const reference = references[field];
  const row =
    reference && typeof value === "string"
      ? lookups?.[reference]?.find((item) => item.id === value)
      : undefined;
  return (
    <>
      {row
        ? displayName(row)
        : reference && typeof value === "string" && value.length === 36
          ? "—"
          : text(value)}
    </>
  );
}
export function StaffTable({
  rows,
  columns,
  href,
  actions,
}: {
  rows: Row[];
  columns: string[];
  href?: (row: Row) => string;
  actions?: (row: Row) => ReactNode;
}) {
  const lookups = useLookups();
  const router = useRouter();
  return (
    <div className="staff-table-wrap">
      <table className="staff-table">
        <thead>
          <tr>
            {columns.map((key) => (
              <th key={key}>
                {columnLabels[key] ?? additionalLabels[key] ?? key}
              </th>
            ))}
            {actions && (
              <th className="staff-action-cell">
                <span className="sr-only">Действия</span>
              </th>
            )}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr
              key={row.id}
              className={href ? "staff-table-row-link" : undefined}
              role={href ? "link" : undefined}
              tabIndex={href ? 0 : undefined}
              onClick={(event) => {
                if (!href) return;
                const target = event.target as HTMLElement;
                if (
                  target.closest(
                    "a,button,input,select,textarea,label,[role='button']",
                  )
                )
                  return;
                router.push(href(row));
              }}
              onKeyDown={(event) => {
                if (!href) return;
                if (event.key !== "Enter" && event.key !== " ") return;
                const target = event.target as HTMLElement;
                if (
                  target.closest("a,button,input,select,textarea,label")
                )
                  return;
                event.preventDefault();
                router.push(href(row));
              }}
            >
              {columns.map((key, index) => (
                <td key={key}>
                  {index === 0 && href ? (
                    <Link className="staff-row-link" href={href(row)}>
                      <Cell
                        field={key}
                        value={row[key]}
                        lookups={lookups.data}
                      />
                    </Link>
                  ) : (
                    <Cell field={key} value={row[key]} lookups={lookups.data} />
                  )}
                </td>
              ))}
              {actions && (
                <td className="staff-action-cell">
                  <div className="flex justify-end gap-1">{actions(row)}</div>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export function Modal({
  title,
  children,
  onClose,
}: {
  title: string;
  children: ReactNode;
  onClose: () => void;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const onCloseRef = useRef(onClose);
  useEffect(() => {
    onCloseRef.current = onClose;
  }, [onClose]);
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    const old = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    // Focus the first form control inside the dialog, not the header close button.
    const focusTarget =
      ref.current?.querySelector<HTMLElement>(
        "textarea,input:not([type='hidden']),select",
      ) ??
      ref.current?.querySelector<HTMLElement>("button:not(.icon-btn)");
    focusTarget?.focus();
    function key(event: KeyboardEvent) {
      if (event.key === "Escape") onCloseRef.current();
      if (event.key === "Tab") {
        const items = ref.current?.querySelectorAll<HTMLElement>(
          "button:not([disabled]),input:not([disabled]),select:not([disabled]),textarea:not([disabled]),a[href]",
        );
        if (!items?.length) return;
        const first = items[0],
          last = items[items.length - 1];
        if (event.shiftKey && document.activeElement === first) {
          event.preventDefault();
          last.focus();
        } else if (!event.shiftKey && document.activeElement === last) {
          event.preventDefault();
          first.focus();
        }
      }
    }
    document.addEventListener("keydown", key);
    return () => {
      document.body.style.overflow = old;
      document.removeEventListener("keydown", key);
      previous?.focus();
    };
  }, []);
  return (
    <div
      className="staff-modal-backdrop"
      onMouseDown={(event) => {
        if (event.target === event.currentTarget) onClose();
      }}
    >
      <div
        ref={ref}
        role="dialog"
        aria-modal="true"
        aria-label={title}
        className="staff-modal"
      >
        <div className="staff-modal-heading">
          <h2>{title}</h2>
          <button
            className="icon-btn"
            title="Закрыть"
            aria-label="Закрыть"
            onClick={onClose}
          >
            <X size={19} />
          </button>
        </div>
        {children}
      </div>
    </div>
  );
}

export function MultiSelect({
  options,
  value,
  onChange,
  placeholder = "Не выбрано",
}: {
  options: Row[];
  value: string[];
  onChange: (value: string[]) => void;
  placeholder?: string;
}) {
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!open) return;
    const handle = (event: MouseEvent) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener("mousedown", handle);
    return () => document.removeEventListener("mousedown", handle);
  }, [open]);
  const selected = options.filter((option) => value.includes(String(option.id)));
  const toggle = (id: string) =>
    onChange(
      value.includes(id)
        ? value.filter((item) => item !== id)
        : [...value, id],
    );
  return (
    <div className={`multi-select ${open ? "is-open" : ""}`} ref={root}>
      <div
        className="multi-select-control"
        role="button"
        tabIndex={0}
        onClick={(event) => {
          event.preventDefault();
          event.stopPropagation();
          setOpen((current) => !current);
        }}
        onKeyDown={(event) => {
          if (event.key === "Enter" || event.key === " ") {
            event.preventDefault();
            setOpen((current) => !current);
          }
        }}
      >
        <span className="multi-select-chips">
          {selected.length === 0 && (
            <span className="multi-select-placeholder">{placeholder}</span>
          )}
          {selected.map((option) => (
            <span className="multi-select-chip" key={option.id}>
              {displayName(option)}
              <button
                type="button"
                aria-label={`Убрать ${displayName(option)}`}
                onClick={(event) => {
                  event.stopPropagation();
                  onChange(value.filter((item) => item !== String(option.id)));
                }}
              >
                <X size={12} />
              </button>
            </span>
          ))}
        </span>
        <button
          type="button"
          className="multi-select-close"
          aria-label={open ? "Закрыть список" : "Открыть список"}
          onClick={(event) => {
            event.stopPropagation();
            setOpen((current) => !current);
          }}
        >
          {open ? <X size={16} /> : <ChevronDown size={16} />}
        </button>
      </div>
      {open && (
        <div className="multi-select-menu" role="listbox" aria-multiselectable>
          {options.length === 0 && (
            <span className="multi-select-empty">Нет вариантов</span>
          )}
          {options.map((option) => {
            const id = String(option.id);
            const active = value.includes(id);
            return (
              <button
                type="button"
                role="option"
                aria-selected={active}
                className={`multi-select-option ${active ? "is-selected" : ""}`}
                key={id}
                onClick={() => toggle(id)}
              >
                <span className="multi-select-check">
                  {active && <Check size={14} />}
                </span>
                {displayName(option)}
              </button>
            );
          })}
        </div>
      )}
    </div>
  );
}

export function RecordForm({
  title,
  fields,
  initial,
  path,
  method,
  onClose,
  onSaved,
}: {
  title: string;
  fields: Field[];
  initial?: Partial<Row>;
  path: string;
  method?: string;
  onClose: () => void;
  onSaved?: () => void;
}) {
  const [values, setValues] = useState<Record<string, Value>>(() =>
    Object.fromEntries(
      fields.map((field) => [
        field.key,
        initial?.[field.key] ??
          (field.type === "checkbox"
            ? false
            : field.key === "order" || field.key === "sortOrder"
              ? 1
              : field.type === "number"
                ? 0
                : ""),
      ]),
    ),
  );
  const [error, setError] = useState(""),
    [busy, setBusy] = useState(false);
  const lookups = useLookups(),
    cache = useQueryClient(),
    { notify } = useToast();
  function change(field: Field, value: Value) {
    setValues((previous) => {
      const next = { ...previous, [field.key]: value };
      if (field.key === "curriculumPracticeId") {
        const row = lookups.data?.["curriculum-practices"]?.find(
          (r) => r.id === value,
        );
        if (row)
          Object.assign(next, {
            name: row.name,
            practiceTypeId: row.practiceTypeId,
            course: row.course,
            hours: row.hours,
            startDate: row.plannedStart ?? "",
            endDate: row.plannedEnd ?? "",
          });
      }
      return next;
    });
  }
  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      await staffWrite(
        path,
        Object.fromEntries(
          Object.entries(values).map(([key, value]) => {
            const field = fields.find((item) => item.key === key);
            if (value === "" || value === null || value === undefined)
              return [key, null];
            if (field?.type === "number") return [key, Number(value)];
            return [key, value];
          }),
        ),
        method ?? "POST",
      );
      await cache.invalidateQueries({ queryKey: ["staff"] });
      notify("Изменения сохранены.", "success");
      onSaved?.();
      onClose();
    } catch (error) {
      setError((error as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal title={title} onClose={onClose}>
      <form onSubmit={submit}>
        <div className="staff-form-grid">
          {fields.map((field) => (
            <label
              key={field.key}
              className={`staff-field ${field.type === "textarea" ? "wide" : ""}`}
            >
              <span>
                {field.label}
                {field.required && <span className="text-danger"> *</span>}
              </span>
              {field.type === "textarea" ? (
                <textarea
                  className="input"
                  rows={4}
                  required={field.required}
                  value={String(values[field.key] ?? "")}
                  onChange={(e) => change(field, e.target.value)}
                />
              ) : field.type === "checkbox" ? (
                <input
                  type="checkbox"
                  checked={Boolean(values[field.key])}
                  onChange={(e) => change(field, e.target.checked)}
                />
              ) : field.type === "multiselect" ? (
                <MultiSelect
                  options={lookups.data?.[field.reference ?? ""] ?? []}
                  value={
                    Array.isArray(values[field.key])
                      ? (values[field.key] as string[])
                      : []
                  }
                  onChange={(next) => change(field, next)}
                  placeholder={`Выберите: ${field.label.toLocaleLowerCase("ru")}`}
                />
              ) : field.type === "select" || field.reference ? (
                <select
                  className="input"
                  aria-label={field.label}
                  required={field.required}
                  value={String(values[field.key] ?? "")}
                  onChange={(e) => change(field, e.target.value)}
                >
                  <option value="">Не выбрано</option>
                  {field.reference
                    ? lookups.data?.[field.reference]?.map((row) => (
                        <option key={row.id} value={row.id}>
                          {displayName(row)}
                        </option>
                      ))
                    : field.options?.map((value) => (
                        <option key={value} value={value}>
                          {statusLabels[value] ?? value}
                        </option>
                      ))}
                </select>
              ) : (
                <input
                  className="input"
                  type={field.type ?? "text"}
                  min={field.type === "number" ? 0 : undefined}
                  step={field.type === "number" ? 1 : undefined}
                  required={field.required}
                  value={String(values[field.key] ?? "")}
                  onChange={(e) =>
                    change(
                      field,
                      field.type === "number"
                        ? e.target.value === ""
                          ? ""
                          : Number(e.target.value)
                        : e.target.value,
                    )
                  }
                />
              )}
            </label>
          ))}
        </div>
        {error && (
          <p role="alert" className="staff-form-error">
            {error}
          </p>
        )}
        <div className="staff-modal-footer">
          <button
            type="button"
            className="btn btn-secondary"
            onClick={onClose}
            disabled={busy}
          >
            Отмена
          </button>
          <button
            className="btn btn-primary"
            disabled={
              busy ||
              Boolean(fields.some((f) => f.reference) && lookups.isPending)
            }
          >
            <Check size={16} />
            {busy ? "Сохранение…" : "Сохранить"}
          </button>
        </div>
      </form>
    </Modal>
  );
}

export function useStaffAction() {
  const cache = useQueryClient(),
    { notify } = useToast();
  const [busy, setBusy] = useState(false);
  return {
    busy,
    run: async (
      path: string,
      body: Record<string, Value> = {},
      method = "POST",
    ) => {
      setBusy(true);
      try {
        await staffWrite(path, body, method);
        await cache.invalidateQueries({ queryKey: ["staff"] });
        notify("Изменения сохранены.", "success");
        return true;
      } catch (error) {
        notify((error as Error).message, "error");
        return false;
      } finally {
        setBusy(false);
      }
    },
  };
}
export function DeleteButton({
  path,
  label = "Удалить запись",
}: {
  path: string;
  label?: string;
}) {
  const [confirm, setConfirm] = useState(false);
  const action = useStaffAction();
  return (
    <>
      <button
        className="icon-btn text-danger"
        title={label}
        aria-label={label}
        onClick={() => setConfirm(true)}
      >
        <Trash2 size={16} />
      </button>
      {confirm && (
        <Modal title={label} onClose={() => setConfirm(false)}>
          <p className="p-5 text-[14px]">Удалить выбранную запись?</p>
          <div className="staff-modal-footer">
            <button
              className="btn btn-secondary"
              onClick={() => setConfirm(false)}
            >
              Отмена
            </button>
            <button
              className="btn btn-danger"
              disabled={action.busy}
              onClick={async () => {
                if (await action.run(path, {}, "DELETE")) setConfirm(false);
              }}
            >
              <Trash2 size={16} />
              Удалить
            </button>
          </div>
        </Modal>
      )}
    </>
  );
}
export function UploadButton({
  path,
  label = "Загрузить файл",
  accept = ".pdf,.docx",
}: {
  path: string;
  label?: string;
  accept?: string;
}) {
  const input = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState(false);
  const cache = useQueryClient(),
    { notify } = useToast();
  return (
    <>
      <input
        className="hidden"
        ref={input}
        type="file"
        accept={accept}
        onChange={async (event) => {
          const file = event.target.files?.[0];
          event.target.value = "";
          if (!file) return;
          setBusy(true);
          try {
            const form = new FormData();
            form.set("file", file);
            await staffRequest(path, { method: "POST", body: form });
            await cache.invalidateQueries({ queryKey: ["staff"] });
            notify("Файл загружен.", "success");
          } catch (error) {
            notify((error as Error).message, "error");
          } finally {
            setBusy(false);
          }
        }}
      />
      <button
        className="btn btn-secondary"
        disabled={busy}
        onClick={() => input.current?.click()}
      >
        <Upload size={16} />
        {busy ? "Загрузка…" : label}
      </button>
    </>
  );
}

export function ResourceList({ resource }: { resource: string }) {
  const user = useStaffUser();
  const config = resources[resource];
  const searchParams = useSearchParams();
  const [search, setSearch] = useState(""),
    [status, setStatus] = useState(searchParams.get("status") ?? ""),
    [page, setPage] = useState(1),
    [edit, setEdit] = useState<Row | null | undefined>(undefined);
  const query = useQuery({
    queryKey: ["staff", resource, search, status, page],
    queryFn: async () =>
      toPage(
        await staffRequest(
          `${resource}?page=${page}&pageSize=15&search=${encodeURIComponent(search)}${status ? `&status=${status}` : ""}`,
        ),
      ),
    enabled: Boolean(config) && (!config.admin || user.role === "admin"),
  });
  if (!config) return <StaffState error={new Error("Раздел не найден.")} />;
  if (config.admin && user.role !== "admin")
    return <StaffState error={new Error("Раздел доступен учебной части.")} />;
  const canEdit =
    !config.readonly && (user.role === "admin" || resource === "tasks");
  const statuses =
    resource === "practices"
      ? ["draft", "planned", "active", "completed", "cancelled"]
      : resource === "contracts"
        ? ["draft", "onApproval", "active", "expired", "terminated"]
        : resource === "curriculum-plans"
          ? ["draft", "active", "archived"]
          : [
              "notUploaded",
              "assigned",
              "inProgress",
              "submitted",
              "accepted",
              "returned",
            ];
  return (
    <>
      <StaffTitle
        title={config.title}
        subtitle={query.data ? `${query.data.total} записей` : undefined}
        actions={
          canEdit && (
            <>
              {resource === "tasks" ? (
                <CreateTaskButton />
              ) : resource === "document-templates" ? (
                <UploadButton
                  path="document-templates"
                  label="Загрузить шаблон"
                  accept=".docx"
                />
              ) : (
                <button className="btn btn-primary" onClick={() => setEdit(null)}>
                  <Plus size={17} />
                  Добавить
                </button>
              )}
            </>
          )
        }
      />
      <div className="staff-toolbar">
        <label className="staff-search">
          <Search size={17} />
          <input
            aria-label="Поиск"
            placeholder="Поиск"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              setPage(1);
            }}
          />
        </label>
        {[
          "practices",
          "documents",
          "tasks",
          "contracts",
          "curriculum-plans",
        ].includes(resource) && (
          <select
            className="input staff-filter"
            aria-label="Статус"
            value={status}
            onChange={(e) => {
              setStatus(e.target.value);
              setPage(1);
            }}
          >
            <option value="">Все статусы</option>
            {statuses.map((s) => (
              <option key={s} value={s}>
                {statusLabels[s] ?? s}
              </option>
            ))}
          </select>
        )}
      </div>
      <StaffState
        loading={query.isPending}
        error={query.error}
        empty={query.data?.items.length === 0}
      />
      {query.data && query.data.items.length > 0 && (
        <>
          <StaffTable
            rows={query.data.items}
            columns={config.columns}
            href={
              resource === "audit-logs" || resource === "notifications"
                ? undefined
                : (row) => `/staff/${resource}/${row.id}`
            }
            actions={(row) =>
              resource === "notifications" ? (
                <button
                  className="icon-btn"
                  aria-label="Отметить прочитанным"
                  title="Отметить прочитанным"
                  onClick={() =>
                    void staffWrite(`notifications/${row.id}/read`, {}).then(
                      () => query.refetch(),
                    )
                  }
                >
                  <Check size={16} />
                </button>
              ) : canEdit ? (
                <>
                  <button
                    className="icon-btn"
                    title="Изменить"
                    aria-label="Изменить"
                    onClick={() => setEdit(row)}
                  >
                    <Pencil size={16} />
                  </button>
                  <DeleteButton path={`${resource}/${row.id}`} />
                </>
              ) : null
            }
          />
          <div className="staff-pagination">
            <span>
              {(page - 1) * 15 + 1}–{Math.min(page * 15, query.data.total)} из{" "}
              {query.data.total}
            </span>
            <div className="flex items-center gap-2">
              <button
                className="icon-btn"
                title="Предыдущая страница"
                aria-label="Предыдущая страница"
                disabled={page === 1}
                onClick={() => setPage((p) => p - 1)}
              >
                <ChevronLeft size={17} />
              </button>
              <span>{page}</span>
              <button
                className="icon-btn"
                title="Следующая страница"
                aria-label="Следующая страница"
                disabled={page * 15 >= query.data.total}
                onClick={() => setPage((p) => p + 1)}
              >
                <ChevronRight size={17} />
              </button>
            </div>
          </div>
        </>
      )}
      {edit !== undefined && (
        <RecordForm
          title={
            edit
              ? `Изменить: ${config.singular.toLocaleLowerCase()}`
              : config.singular
          }
          fields={config.fields}
          initial={edit ?? undefined}
          path={`${resource}${edit ? `/${edit.id}` : ""}`}
          method={edit ? "PATCH" : "POST"}
          onClose={() => setEdit(undefined)}
        />
      )}
    </>
  );
}

export function FileList({
  resource,
  id,
}: {
  resource: "contracts" | "document-templates";
  id: string;
}) {
  const query = useQuery({
    queryKey: ["staff", resource, id, "files"],
    queryFn: () => staffRequest<Row[]>(`${resource}/${id}/files`),
  });
  const action = useStaffAction();
  return (
    <>
      <div className="staff-section-heading">
        <h2>Файлы</h2>
        {resource === "contracts" && (
          <button
            className="btn btn-primary"
            disabled={action.busy}
            onClick={() => void action.run(`contracts/${id}/generate`, {})}
          >
            <Plus size={16} />
            Сформировать договор
          </button>
        )}
        <UploadButton
          path={`${resource}/${id}/files`}
          accept={resource === "document-templates" ? ".docx" : ".pdf,.docx"}
        />
      </div>
      <StaffState
        loading={query.isPending}
        error={query.error}
        empty={query.data?.length === 0}
      />
      {query.data && (
        <StaffTable
          rows={query.data}
          columns={["fileName", "createdAt"]}
          actions={(file) => (
            <>
              <a
                className="icon-btn"
                title="Скачать"
                aria-label="Скачать"
                href={staffFileUrl(
                  `${resource}/${id}/files/${file.id}/download`,
                )}
                download
              >
                <Download size={16} />
              </a>
              {resource === "contracts" && (
                <DeleteButton path={`${resource}/${id}/files/${file.id}`} />
              )}
            </>
          )}
        />
      )}
    </>
  );
}
