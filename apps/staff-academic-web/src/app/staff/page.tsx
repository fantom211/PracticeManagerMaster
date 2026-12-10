"use client";
import { useQuery } from "@tanstack/react-query";
import { ArrowUpRight, Building2, CalendarDays, ChevronDown, ChevronUp, ClipboardList, FileClock, FileWarning, GraduationCap, Users } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { staffRequest, rowsOf, asRow, text, labels, type Row } from "@/lib/staff-api";
import { StatusPill } from "@/components/ui";

export default function StaffDashboard() {
  const summary = useQuery({ queryKey: ["staff", "summary"], queryFn: () => staffRequest<Row>("dashboard/summary") });
  const practices = useQuery({ queryKey: ["staff", "current-practices"], queryFn: () => staffRequest("dashboard/current-practices") });
  const deadlines = useQuery({ queryKey: ["staff", "deadlines"], queryFn: () => staffRequest<Row>("dashboard/upcoming-deadlines") });
  const cards = [["Активные практики", "activePractices", ClipboardList, "blue", "practices"], ["Студенты на практике", "totalStudents", Users, "purple", "students"], ["Завершили практику", "completedStudents", GraduationCap, "green", "assessments"], ["На проверке", "documentsOnReview", FileClock, "orange", "documents?status=submitted"], ["Без полного комплекта", "missingDocuments", FileWarning, "red", "documents?status=notUploaded"], ["Истекающие договоры", "organizationsWithExpiringContracts", Building2, "teal", "contracts"]] as const;
  return <><div className="staff-heading"><div><div className="staff-eyebrow">УПРАВЛЕНИЕ ПРАКТИКОЙ</div><h1 className="page-title">Обзор учебной части</h1><p className="page-subtitle">Практики, студенты и документы колледжа</p></div><Link className="btn btn-primary" href="/staff/practices">Открыть практики<ArrowUpRight size={17} /></Link></div>
    {summary.error && <div className="staff-error">{summary.error.message}</div>}
    <div className="staff-stats">{cards.map(([label, key, Icon, color, href]) => <Link href={`/staff/${href}`} className="staff-stat" key={key}><div className={`staff-stat-icon ${color}`}><Icon size={21} /></div><span>{label}</span><strong>{summary.isPending ? "—" : text(summary.data?.[key] ?? 0)}</strong><ArrowUpRight className="staff-stat-arrow" size={16} /></Link>)}</div>
    <section className="staff-section"><div className="staff-section-head"><h2 className="section-title">Текущие практики</h2><Link href="/staff/practices" className="staff-link">Все практики <ArrowUpRight size={16} /></Link></div><div className="staff-table-wrap"><table className="staff-table"><thead><tr><th>Практика</th><th>Группа</th><th>Преподаватель</th><th>Период</th><th>Студенты</th><th>Статус</th></tr></thead><tbody>{rowsOf(practices.data).map((row, i) => <tr key={text(row.id) || i}><td><Link className="staff-link" href={`/staff/practices/${row.id}`}>{text(row.name ?? row.practiceName)}</Link></td><td>{text(row.groupName ?? row.group)}</td><td>{text(row.teacherName ?? row.teacher)}</td><td>{date(row.startDate)} — {date(row.endDate)}</td><td>{text(row.participantCount ?? row.studentsCount ?? row.participants ?? "—")}</td><td><StatusPill label={labels[text(row.status)] ?? "Активна"} tone="success" /></td></tr>)}</tbody></table>{!rowsOf(practices.data).length && <div className="staff-empty">{practices.isPending ? "Загрузка практик…" : practices.error ? practices.error.message : "Нет активных практик"}</div>}</div></section>
    <DeadlinesSection data={deadlines.data} loading={deadlines.isPending} error={deadlines.error?.message} />
  </>;
}

function date(value: unknown) { return value ? new Date(text(value)).toLocaleDateString("ru-RU") : "—"; }

function DeadlinesSection({ data, loading, error }: { data: Row | undefined; loading: boolean; error?: string }) {
  const [open, setOpen] = useState(false);
  const items: Row[] = [
    ...rowsOf(data?.tasks).map((item) => ({ ...item, dateValue: item.deadline, kind: "task" })),
    ...rowsOf(data?.documents).map((item) => ({ ...item, title: `Документ: ${text(item.name)}`, dateValue: item.dueDate, kind: "document" })),
    ...rowsOf(data?.practices).map((item) => ({ ...item, title: `Окончание практики: ${text(item.name)}`, dateValue: item.date, kind: "practice" })),
  ].filter((item) => text(item.dateValue)).sort((a, b) => text(a.dateValue).localeCompare(text(b.dateValue)));
  const visible = open ? items : items.slice(0, 3);
  return <section className="staff-section">
    <div className="staff-section-head">
      <div>
        <h2 className="section-title">Ближайшие сроки</h2>
        <p className="page-subtitle">{open ? "Все ближайшие задания, документы и практики" : `Самые горячие сроки${items.length > 3 ? ` · показаны 3 из ${items.length}` : ""}`}</p>
      </div>
      <div className="flex items-center gap-3">
        {items.length > 3 && <button type="button" className="btn btn-secondary btn-sm" onClick={() => setOpen((value) => !value)}>{open ? <ChevronUp size={15} /> : <ChevronDown size={15} />}{open ? "Свернуть" : `Показать все (${items.length})`}</button>}
        <Link className="staff-link" href="/staff/documents">Документы <ArrowUpRight size={16} /></Link>
      </div>
    </div>
    <div className="staff-deadlines">
      {visible.map((item, index) => <div className="staff-deadline" key={`${text(item.id)}-${index}`}>
        <div className={`staff-stat-icon ${item.kind === "document" ? "orange" : item.kind === "task" ? "blue" : "green"}`}><FileClock size={19} /></div>
        <div><strong>{text(item.title ?? item.name)}</strong><small>{text(asRow(item.participant).name ?? item.practiceName ?? "Практика")}</small></div>
        <time>{date(item.dateValue)}</time>
      </div>)}
      {!items.length && <div className="staff-empty">{loading ? "Загрузка сроков…" : error ?? "Ближайших сроков нет"}</div>}
      {!open && items.length > 3 && <div className="staff-empty">Ещё {items.length - 3} сроков скрыто</div>}
    </div>
  </section>;
}
