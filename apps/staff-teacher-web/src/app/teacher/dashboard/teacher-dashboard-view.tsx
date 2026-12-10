"use client";

import { useQuery } from "@tanstack/react-query";
import { AlertTriangle, ArrowRight, BriefcaseBusiness, CalendarDays, ChevronDown, ChevronUp, FileText, Users } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { teacherApi, teacherQueryKeys, errorMessage } from "@/lib/api";
import { formatDate, formatDateTime, relativeDays } from "@/lib/format";
import { stageTone } from "@/lib/statuses";
import type { DeadlineDto, TeacherPracticeSummary } from "@/lib/types";
import { Card, EmptyState, ErrorState, PageHeader, SkeletonCard, SkeletonTable, StatusPill } from "@/components/ui";

export function TeacherDashboardView() {
  const query = useQuery({ queryKey: teacherQueryKeys.dashboard, queryFn: teacherApi.dashboard });
  const [deadlinesOpen, setDeadlinesOpen] = useState(false);

  if (query.isError) {
    return <ErrorState message={errorMessage(query.error)} onRetry={() => void query.refetch()} />;
  }
  if (query.isPending || !query.data) {
    return (
      <div className="flex flex-col gap-5">
        <div className="skeleton h-9 w-72" />
        <div className="grid gap-4 md:grid-cols-4">
          <SkeletonCard lines={2} />
          <SkeletonCard lines={2} />
          <SkeletonCard lines={2} />
          <SkeletonCard lines={2} />
        </div>
        <SkeletonCard lines={4} />
        <SkeletonTable rows={4} />
      </div>
    );
  }

  const d = query.data;
  const practices = d.practices;
  const activePractices = practices.filter((p) => p.status !== "completed");
  const studentsInProgress = practices.reduce((sum, p) => sum + p.studentsInProgress, 0);
  const problemStages = d.overdueStages;
  const sortedDeadlines = [...d.upcomingDeadlines].sort((a, b) => a.date.localeCompare(b.date));
  const visibleDeadlines = deadlinesOpen ? sortedDeadlines : sortedDeadlines.slice(0, 3);

  return (
    <>
      <PageHeader
        title="Рабочий стол преподавателя"
        subtitle="Назначенные практики, документы на проверке и ближайшие сроки"
      />

      <div className="grid grid-cols-2 gap-4 xl:grid-cols-4">
        <SummaryCard icon={BriefcaseBusiness} label="Практики в работе" value={activePractices.length} />
        <SummaryCard icon={Users} label="Студентов в процессе" value={studentsInProgress} />
        <SummaryCard icon={FileText} label="Документов на проверке" value={d.awaitingReview.length} />
        <SummaryCard icon={AlertTriangle} label="Проблемные этапы" value={problemStages.length} tone="warning" />
      </div>

      <Card className="min-w-0">
        <div className="card-header">
          <div>
            <h2 className="section-title">Практики, закреплённые за преподавателем</h2>
            <p className="section-subtitle">Сводка по практикам и студентам</p>
          </div>
          <Link href="/teacher/practices" className="inline-flex items-center gap-1 text-[13px] font-semibold text-primary hover:text-primary-hover">
            Все практики <ArrowRight size={14} />
          </Link>
        </div>
        {practices.length === 0 ? (
          <EmptyState
            icon={BriefcaseBusiness}
            title="Практики не назначены"
            description="Когда учебная часть закрепит вас на практику, она появится здесь."
          />
        ) : (
          <div className="flex flex-col gap-4">
            {practices.map((item) => (
              <PracticeTeacherCard key={item.teacherPracticeId} item={item} />
            ))}
          </div>
        )}
      </Card>

      <Card className="min-w-0">
        <div className="card-header">
          <div>
            <h2 className="section-title">Документы на проверке</h2>
            <p className="section-subtitle">Поступления студентов, ожидающие решения преподавателя</p>
          </div>
          <Link href="/teacher/documents" className="inline-flex items-center gap-1 text-[13px] font-semibold text-primary hover:text-primary-hover">
            К проверке <ArrowRight size={14} />
          </Link>
        </div>
        {d.awaitingReview.length === 0 ? (
          <EmptyState icon={FileText} title="Пока нет документов на проверке" />
        ) : (
          <div className="flex flex-col gap-3">
            {d.awaitingReview.map((doc) => (
              <Link
                key={doc.documentId}
                href={`/teacher/documents/${doc.documentId}`}
                className="flex flex-wrap items-start justify-between gap-3 rounded-xl border border-line p-4 transition-colors hover:border-primary/40 hover:bg-[#FAFCFF]"
              >
                <div className="min-w-0">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="text-[13px] font-semibold text-primary">{doc.moduleCode}</span>
                    <StatusPill label={doc.statusLabel} tone="warning" />
                  </div>
                  <div className="mt-1 text-[14px] font-semibold text-ink">{doc.studentName}</div>
                  <div className="mt-0.5 text-[13px] text-ink">{doc.practiceName}</div>
                  <div className="mt-0.5 text-[12px] text-muted">Документ: {doc.typeName}</div>
                </div>
                <div className="text-right text-[12px] text-muted">
                  Обновлён: {formatDateTime(doc.updatedAt)}
                  <div className="mt-1 font-semibold text-ink">Версия: v{doc.currentVersionNumber ?? 0}</div>
                </div>
              </Link>
            ))}
          </div>
        )}
      </Card>

      <Card>
        <div className="card-header">
          <div>
            <h2 className="section-title">Требуют внимания</h2>
            <p className="section-subtitle">Проблемные или просроченные этапы практик</p>
          </div>
        </div>
        {problemStages.length === 0 ? (
          <EmptyState icon={AlertTriangle} title="Проблемных этапов нет" />
        ) : (
          <div className="flex flex-col gap-3">
            {problemStages.map((problem) => (
              <div
                key={`${problem.participantId}-${problem.stageId}`}
                className="flex items-start gap-3 rounded-lg border border-danger/20 bg-danger-soft/30 px-3 py-2.5"
              >
                <AlertTriangle size={16} className="mt-0.5 shrink-0 text-danger" />
                <div className="min-w-0 flex-1">
                  <div className="text-[13px] font-medium text-ink">
                    {problem.practiceName} — {problem.stageName}
                  </div>
                  <div className="text-[12px] text-muted">
                    {problem.reason}
                    {problem.plannedEnd ? ` · до ${formatDate(problem.plannedEnd)}` : ""}
                  </div>
                </div>
                <StatusPill label="Проблема" tone={stageTone("problem")} dot={false} />
              </div>
            ))}
          </div>
        )}
      </Card>

      <Card>
        <div className="card-header flex-wrap gap-3">
          <div>
            <h2 className="section-title">Ближайшие сроки</h2>
            <p className="section-subtitle">
              {deadlinesOpen
                ? "Все ближайшие задания, документы и окончания практик"
                : `Самые горячие сроки${sortedDeadlines.length > 3 ? ` · показаны 3 из ${sortedDeadlines.length}` : ""}`}
            </p>
          </div>
          {sortedDeadlines.length > 3 && (
            <button type="button" className="btn btn-ghost btn-sm" onClick={() => setDeadlinesOpen((value) => !value)}>
              {deadlinesOpen ? <ChevronUp size={15} /> : <ChevronDown size={15} />}
              {deadlinesOpen ? "Свернуть" : `Показать все (${sortedDeadlines.length})`}
            </button>
          )}
        </div>
        {sortedDeadlines.length === 0 ? (
          <EmptyState icon={CalendarDays} title="Ближайших сроков нет" />
        ) : (
          <div className="flex flex-col divide-y divide-line-soft">
            {visibleDeadlines.map((deadline) => (
              <DeadlineRow key={`${deadline.participantId}-${deadline.date}-${deadline.kind}-${deadline.title}`} deadline={deadline} />
            ))}
          </div>
        )}
      </Card>
    </>
  );
}

function PracticeTeacherCard({ item }: { item: TeacherPracticeSummary }) {
  return (
    <Link
      href={`/teacher/practices/${item.teacherPracticeId}`}
      className="block rounded-xl border border-line p-4 transition-colors hover:border-primary/40 hover:bg-[#FAFCFF]"
    >
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-[14px] font-semibold text-ink">{item.moduleCode}</span>
            <StatusPill label={item.statusLabel} tone={item.status === "completed" ? "success" : "info"} />
          </div>
          <div className="mt-0.5 text-[13px] text-ink">{item.practiceName}</div>
          <div className="mt-0.5 text-[12px] text-muted">
            {item.organization} · {formatDate(item.dateStart)} — {formatDate(item.dateEnd)}
          </div>
        </div>
        <div className="text-right">
          <div className="text-[13px] font-semibold text-ink">Студентов: {item.studentsTotal}</div>
          <div className="mt-0.5 text-[12px] text-muted">В процессе: {item.studentsInProgress}</div>
          <div className="mt-0.5 text-[12px] text-muted">Документов на проверке: {item.documentsAwaitingReview}</div>
        </div>
      </div>
      <div className="mt-3">
        <div className="progress-track">
          <div className="progress-fill" style={{ width: `${Math.min(100, Math.max(0, item.progressPercent))}%` }} />
        </div>
        <div className="mt-1 text-[11px] text-muted">Прогресс: {item.progressPercent}%</div>
      </div>
    </Link>
  );
}

function SummaryCard({
  icon: Icon,
  label,
  value,
  tone = "neutral",
}: {
  icon: typeof BriefcaseBusiness;
  label: string;
  value: string | number;
  tone?: "neutral" | "warning";
}) {
  const content = (
    <div className="flex items-start gap-3">
      <div className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-xl ${tone === "warning" ? "bg-warning-soft text-warning" : "bg-primary-soft text-primary"}`}>
        <Icon size={20} />
      </div>
      <div className="min-w-0">
        <div className="text-[24px] font-bold leading-none text-ink">{value}</div>
        <div className="mt-1 text-[12px] text-muted">{label}</div>
      </div>
    </div>
  );
  return <Card className="p-4">{content}</Card>;
}

function DeadlineRow({ deadline }: { deadline: DeadlineDto }) {
  const overdue = deadline.daysLeft < 0;
  return (
    <div className="flex items-start gap-3 py-3 first:pt-0 last:pb-0">
      <span className={`mt-1 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg ${overdue ? "bg-danger-soft text-danger" : "bg-primary-soft text-primary"}`}>
        <CalendarDays size={15} />
      </span>
      <div className="min-w-0 flex-1">
        <div className="text-[13px] font-medium text-ink">{deadline.title}</div>
        <div className="text-[12px] text-muted">{deadline.practiceName}</div>
        <div className={`mt-0.5 block text-[11px] font-semibold ${overdue ? "text-danger" : "text-muted"}`}>
          {formatDate(deadline.date)} · {relativeDays(deadline.daysLeft)}
        </div>
      </div>
    </div>
  );
}
