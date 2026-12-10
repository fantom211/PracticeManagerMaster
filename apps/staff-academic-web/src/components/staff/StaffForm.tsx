"use client";
import { useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { useQuery } from "@tanstack/react-query";
import { LoaderCircle, Save, X } from "lucide-react";
import { allRows, rowName, text, type Row } from "@/lib/staff-api";
import type { Field } from "@/lib/staff-model";

export function StaffModal({ title, children, close }: { title: string; children: ReactNode; close: () => void }) {
  const ref = useRef<HTMLDivElement>(null);
  const closeRef = useRef(close);
  closeRef.current = close;
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") closeRef.current();
      if (e.key !== "Tab") return;
      const nodes = ref.current?.querySelectorAll<HTMLElement>("button:not(:disabled),input,select,textarea,a[href]");
      if (!nodes?.length) return;
      const first = nodes[0], last = nodes[nodes.length - 1];
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    };
    document.addEventListener("keydown", onKey);
    ref.current?.querySelector<HTMLElement>(".staff-modal-body input:not([type=hidden]), .staff-modal-body select, .staff-modal-body textarea, .staff-modal-body button")?.focus();
    const overflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      document.removeEventListener("keydown", onKey);
      document.body.style.overflow = overflow;
      previous?.focus();
    };
  }, []);
  return <div className="staff-modal-overlay" onMouseDown={e => { if (e.target === e.currentTarget) close(); }}><div ref={ref} className="staff-modal" role="dialog" aria-modal="true" aria-label={title}><div className="staff-modal-head"><h2>{title}</h2><button className="icon-btn" title="Закрыть" onClick={close}><X size={18} /></button></div><div className="staff-modal-body">{children}</div></div></div>;
}

export async function loadLookup(source: string): Promise<Row[]> {
  if (source === "participants") { const practices = await allRows("practices"); const groups = await Promise.all(practices.map(async p => (await allRows(`practices/${p.id}/participants`)).map(row => ({ ...row, name: `${rowName((row.student ?? {}) as Row)} · ${rowName(p)}` })))); return groups.flat(); }
  if (source === "curriculum-rows") { const plans = await allRows("curriculum-plans"); return (await Promise.all(plans.map(async p => (await allRows(`curriculum-plans/${p.id}/practices`)).map(row => ({ ...row, name: `${rowName(row)} · ${p.academicYear}` }))))).flat(); }
  return allRows(source);
}

export function LookupSelect({ field, value, change }: { field: Field; value: unknown; change: (value: string) => void }) {
  const query = useQuery({ queryKey: ["staff", "lookup", field.source], queryFn: () => loadLookup(field.source!), enabled: !!field.source, staleTime: 30000 });
  return <><select required={field.required} value={text(value)} onChange={e => change(e.target.value)} disabled={query.isPending && !!field.source}><option value="">{query.isPending && field.source ? "Загрузка…" : "Не выбрано"}</option>{field.options?.map(o => <option key={o} value={o}>{o}</option>)}{query.data?.map(row => <option key={text(row.id)} value={text(row.id)}>{rowName(row)}</option>)}</select>{query.error && <span className="text-danger">{query.error.message}</span>}</>;
}

export function StaffForm({ fields, initial = {}, save, close, file = false }: { fields: Field[]; initial?: Row; save: (body: Row, upload?: File) => Promise<void>; close: () => void; file?: boolean }) {
  const [values, setValues] = useState<Row>(initial); const [upload, setUpload] = useState<File>(); const [busy, setBusy] = useState(false); const [error, setError] = useState("");
  const update = (key: string, value: unknown) => setValues(v => ({ ...v, [key]: value }));
  async function submit(e: FormEvent) { e.preventDefault(); setError(""); setBusy(true); const body: Row = {}; for (const field of fields) { const value = values[field.key]; body[field.key] = field.type === "checkbox" ? Boolean(value) : field.type === "number" ? value === "" || value == null ? null : Number(value) : value === "" || value == null ? null : value; } try { await save(body, upload); close(); } catch (e) { setError((e as Error).message); } finally { setBusy(false); } }
  return <form onSubmit={submit}><div className="staff-form-grid">{fields.map(field => <label className={`${field.type === "textarea" ? "staff-form-wide" : ""} ${field.type === "checkbox" ? "staff-check" : ""}`} key={field.key}>{field.type === "checkbox" ? <><input type="checkbox" checked={Boolean(values[field.key])} onChange={e => update(field.key, e.target.checked)} />{field.label}</> : <>{field.label}{field.required ? " *" : ""}{field.type === "select" ? <LookupSelect field={field} value={values[field.key]} change={v => update(field.key, v)} /> : field.type === "textarea" ? <textarea required={field.required} value={text(values[field.key])} onChange={e => update(field.key, e.target.value)} /> : <input required={field.required} type={field.type ?? "text"} value={text(values[field.key])} onChange={e => update(field.key, e.target.value)} />}</>}</label>)}{file && <label className="staff-form-wide">Файл DOCX *<input type="file" accept=".docx" required onChange={e => setUpload(e.target.files?.[0])} /></label>}</div>{error && <div className="staff-error mt-4" role="alert">{error}</div>}<div className="staff-modal-actions"><button type="button" disabled={busy} className="btn btn-secondary" onClick={close}>Отмена</button><button disabled={busy} type="submit" className="btn btn-primary">{busy ? <LoaderCircle size={16} className="animate-spin" /> : <Save size={16} />}Сохранить</button></div></form>;
}
