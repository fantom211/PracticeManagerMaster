"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { BookOpen, CalendarDays, ChevronDown, ChevronUp, ClipboardList, MessageSquareText, Save, Send } from "lucide-react";
import { useState } from "react";
import { useToast } from "@/components/ToastProvider";
import { api, errorMessage, queryKeys } from "@/lib/api";
import { formatDate, formatDateTime } from "@/lib/format";
import { taskTone } from "@/lib/statuses";
import type { AssignmentListItem } from "@/lib/types";
import {
  Alert,
  Button,
  Card,
  EmptyState,
  ErrorState,
  PageHeader,
  SkeletonCard,
  StatusPill,
} from "@/components/ui";

export function AssignmentsView() {
  const query = useQuery({ queryKey: queryKeys.assignments, queryFn: api.assignments });
  const tasksQuery = useQuery({ queryKey: queryKeys.tasks, queryFn: api.tasks });

  if (query.isError) {
    return <ErrorState message={errorMessage(query.error)} onRetry={() => void query.refetch()} />;
  }
  if (query.isPending || !query.data) {
    return (
      <div className="flex flex-col gap-5">
        <div className="skeleton h-9 w-64" />
        <SkeletonCard lines={4} />
        <SkeletonCard lines={4} />
      </div>
    );
  }

  const items = query.data.items;
  const tasks = tasksQuery.data ?? [];

  return (
    <>
      <PageHeader
        title="Задания"
        subtitle="Задания преподавателя и отчёт студента по каждой практике"
      />

      <section className="flex flex-col gap-4">
        <div>
          <h2 className="section-title">Задания преподавателя</h2>
          <p className="section-subtitle">Сроки, статусы и комментарии по текущим практикам</p>
        </div>
        {tasksQuery.isError ? (
          <ErrorState message={errorMessage(tasksQuery.error)} onRetry={() => void tasksQuery.refetch()} />
        ) : tasksQuery.isPending ? (
          <SkeletonCard lines={3} />
        ) : tasks.length === 0 ? (
          <Card>
            <EmptyState
              icon={ClipboardList}
              title="Заданий пока нет"
              description="Когда преподаватель назначит задание, оно появится здесь."
            />
          </Card>
        ) : (
          <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
            {tasks.map((task) => (
              <Card key={task.id}>
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <h3 className="text-[15px] font-semibold text-ink">{task.title}</h3>
                  <StatusPill label={task.statusLabel} tone={taskTone(task.status)} />
                </div>
                {task.description && <p className="mt-2 text-[13px] text-muted">{task.description}</p>}
                <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-2 text-[12px] text-muted">
                  <span className="inline-flex items-center gap-1.5">
                    <CalendarDays size={14} className="text-primary" />
                    Срок: <strong className="font-semibold text-ink">{formatDate(task.deadline)}</strong>
                  </span>
                  <span>{task.isGroup ? "Групповое задание" : "Индивидуальное задание"}</span>
                </div>
                {task.teacherComment && (
                  <div className="mt-3 flex gap-2 rounded-lg bg-warning-soft px-3 py-2 text-[12px] text-warning">
                    <MessageSquareText size={15} className="mt-0.5 shrink-0" />
                    <span>{task.teacherComment}</span>
                  </div>
                )}
              </Card>
            ))}
          </div>
        )}
      </section>

      <section className="flex flex-col gap-4">
        <div>
          <h2 className="section-title">Задания на практику и отчёты</h2>
          <p className="section-subtitle">Индивидуальные задания и отчёт студента по практике</p>
        </div>
        {items.length === 0 ? (
          <Card>
            <EmptyState
              icon={BookOpen}
              title="Заданий на практику пока нет"
              description="Когда преподаватель назначит задание по практике, оно появится здесь."
            />
          </Card>
        ) : (
          <div className="flex flex-col gap-4">
            {items.map((item) => (
              <AssignmentCard key={item.assignmentId} item={item} />
            ))}
          </div>
        )}
      </section>
    </>
  );
}

function AssignmentCard({ item }: { item: AssignmentListItem }) {
  const [open, setOpen] = useState(false);
  return (
    <Card className="p-0 overflow-hidden">
      <button
        type="button"
        className="flex w-full items-start justify-between gap-4 p-5 text-left hover:bg-[#FAFCFF]"
        onClick={() => setOpen((v) => !v)}
        aria-expanded={open}
      >
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-[13px] font-semibold text-primary">{item.moduleCode}</span>
            <StatusPill
              label={item.statusLabel}
              tone={item.status === "submitted" ? "success" : "neutral"}
            />
            <span className="text-[12px] text-muted">v{item.templateVersion}</span>
          </div>
          <h2 className="mt-1 text-[16px] font-semibold text-ink">{item.title}</h2>
          <p className="mt-0.5 text-[13px] text-muted">
            {item.practiceName} · {item.organization}
          </p>
          <p className="mt-1 text-[12px] text-muted">
            {formatDate(item.dateStart)} — {formatDate(item.dateEnd)}
            {item.reportSubmittedAt
              ? ` · Отчёт отправлен ${formatDateTime(item.reportSubmittedAt)}`
              : item.reportUpdatedAt
                ? ` · Черновик ${formatDateTime(item.reportUpdatedAt)}`
                : " · Отчёт не заполнен"}
          </p>
        </div>
        <span className="mt-1 shrink-0 text-muted">
          {open ? <ChevronUp size={18} /> : <ChevronDown size={18} />}
        </span>
      </button>
      {open && <AssignmentEditor participantId={item.participantId} canEdit={item.canEditReport} />}
    </Card>
  );
}

function AssignmentEditor({ participantId, canEdit }: { participantId: string; canEdit: boolean }) {
  const queryClient = useQueryClient();
  const { notify } = useToast();
  const detailQuery = useQuery({
    queryKey: queryKeys.internshipDetail(participantId),
    queryFn: () => api.internshipDetail(participantId),
  });

  const assignment = detailQuery.data?.assignment ?? null;
  const [draft, setDraft] = useState<{ completedTasks: string; acquiredSkills: string; didacticUnits: string } | null>(null);
  const [serverError, setServerError] = useState<string | null>(null);

  const current = draft ?? {
    completedTasks: assignment?.completedTasks ?? "",
    acquiredSkills: assignment?.acquiredSkills ?? "",
    didacticUnits: assignment?.didacticUnits ?? "",
  };

  const invalidate = async () => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: queryKeys.assignments }),
      queryClient.invalidateQueries({ queryKey: queryKeys.internshipDetail(participantId) }),
      queryClient.invalidateQueries({ queryKey: queryKeys.dashboard }),
    ]);
  };

  const saveMutation = useMutation({
    mutationFn: () =>
      api.updateAssignmentReport(participantId, {
        completedTasks: current.completedTasks,
        acquiredSkills: current.acquiredSkills,
        didacticUnits: current.didacticUnits,
      }),
    onSuccess: async () => {
      setServerError(null);
      setDraft(null);
      await invalidate();
      notify("Отчёт сохранён.");
    },
    onError: (err: unknown) => {
      const msg = errorMessage(err);
      setServerError(msg);
      notify(msg, "error");
    },
  });

  const submitMutation = useMutation({
    mutationFn: async () => {
      await api.updateAssignmentReport(participantId, {
        completedTasks: current.completedTasks,
        acquiredSkills: current.acquiredSkills,
        didacticUnits: current.didacticUnits,
      });
      return api.submitAssignmentReport(participantId);
    },
    onSuccess: async () => {
      setServerError(null);
      setDraft(null);
      await invalidate();
      notify("Отчёт по заданию отправлен.");
    },
    onError: (err: unknown) => {
      const msg = errorMessage(err);
      setServerError(msg);
      notify(msg, "error");
    },
  });

  if (detailQuery.isError) {
    return (
      <div className="border-t border-line p-5">
        <ErrorState message={errorMessage(detailQuery.error)} onRetry={() => void detailQuery.refetch()} />
      </div>
    );
  }
  if (detailQuery.isPending || !assignment) {
    return (
      <div className="border-t border-line p-5">
        <div className="skeleton h-24" />
      </div>
    );
  }

  const editable = canEdit && !assignment.reportSubmittedAt;
  const busy = saveMutation.isPending || submitMutation.isPending;

  return (
    <div className="border-t border-line p-5">
      <div className="grid grid-cols-1 gap-5 xl:grid-cols-2">
        <div className="flex flex-col gap-4">
          <div>
            <div className="text-[12px] font-medium text-muted">Содержание задания (от преподавателя)</div>
            <div className="mt-1 whitespace-pre-line rounded-lg bg-neutral-soft p-3 text-[13px] text-ink">
              {assignment.instructorContent || "—"}
            </div>
          </div>
          <div>
            <div className="text-[12px] font-medium text-muted">Требования</div>
            <div className="mt-1 whitespace-pre-line rounded-lg bg-neutral-soft p-3 text-[13px] text-ink">
              {assignment.requirements || "—"}
            </div>
          </div>
          <div className="text-[12px] text-muted">
            Назначено: {formatDateTime(assignment.assignedAt)} · Версия шаблона: v{assignment.templateVersion}
          </div>
        </div>

        <div className="flex flex-col gap-4">
          <div>
            <label className="label" htmlFor={`completed-${participantId}`}>Выполненные задачи</label>
            <textarea
              id={`completed-${participantId}`}
              className="textarea min-h-[96px]"
              value={current.completedTasks}
              disabled={!editable || busy}
              onChange={(e) => setDraft({ ...current, completedTasks: e.target.value })}
              placeholder="Опишите выполненные задачи"
            />
          </div>
          <div>
            <label className="label" htmlFor={`skills-${participantId}`}>Приобретённые навыки</label>
            <textarea
              id={`skills-${participantId}`}
              className="textarea min-h-[96px]"
              value={current.acquiredSkills}
              disabled={!editable || busy}
              onChange={(e) => setDraft({ ...current, acquiredSkills: e.target.value })}
              placeholder="Опишите приобретённые навыки"
            />
          </div>
          <div>
            <label className="label" htmlFor={`didactic-${participantId}`}>Дидактические единицы / выводы</label>
            <textarea
              id={`didactic-${participantId}`}
              className="textarea min-h-[96px]"
              value={current.didacticUnits}
              disabled={!editable || busy}
              onChange={(e) => setDraft({ ...current, didacticUnits: e.target.value })}
              placeholder="Укажите дидактические единицы и выводы"
            />
          </div>

          {!editable && (
            <Alert tone="info">
              {assignment.reportSubmittedAt
                ? "Отчёт отправлен. Редактирование недоступно."
                : "Редактирование отчёта недоступно."}
            </Alert>
          )}
          {serverError && <Alert tone="error">{serverError}</Alert>}

          {editable && (
            <div className="flex flex-wrap items-center gap-3">
              <Button
                variant="secondary"
                icon={Save}
                disabled={busy}
                onClick={() => saveMutation.mutate()}
              >
                Сохранить черновик
              </Button>
              <Button
                variant="primary"
                icon={Send}
                disabled={busy}
                onClick={() => {
                  if (window.confirm("Отправить отчёт по заданию? После отправки редактирование будет недоступно.")) {
                    submitMutation.mutate();
                  }
                }}
              >
                Отправить отчёт
              </Button>
              <span className="text-[12px] text-muted">
                {assignment.reportUpdatedAt ? `Сохранено: ${formatDateTime(assignment.reportUpdatedAt)}` : "Черновик ещё не сохранён"}
              </span>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
