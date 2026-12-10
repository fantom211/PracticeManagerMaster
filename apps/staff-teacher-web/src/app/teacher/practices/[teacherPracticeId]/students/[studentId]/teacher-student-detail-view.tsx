"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, Award, BookOpen, BriefcaseBusiness, Building2, CalendarDays, CheckCircle2, ClipboardList, Play, Send } from "lucide-react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useState } from "react";
import { teacherApi, teacherQueryKeys, errorMessage } from "@/lib/api";
import { useToast } from "@/components/ToastProvider";
import { Button, Card, EmptyState, ErrorState, LoadingScreen, PageHeader, SkeletonCard, StatusPill } from "@/components/ui";
import { formatDate, formatDateTime } from "@/lib/format";
import { participantTone, stageTone, taskTone } from "@/lib/statuses";
import type { TaskItem } from "@/lib/types";

export function TeacherStudentDetailView() {
  const params = useParams<{ teacherPracticeId: string; studentId: string }>();
  const teacherPracticeId = params.teacherPracticeId;
  const studentId = params.studentId;
  const queryClient = useQueryClient();
  const { notify } = useToast();

  const detailQuery = useQuery({
    queryKey: teacherQueryKeys.studentPractice(studentId),
    queryFn: () => teacherApi.studentPractice(studentId),
  });
  const tasksQuery = useQuery({
    queryKey: teacherQueryKeys.tasks(studentId),
    queryFn: () => teacherApi.tasks(studentId),
  });

  const setStageStatusMutation = useMutation({
    mutationFn: (input: { stageId: string; status: string }) =>
      teacherApi.setParticipantStage(studentId, input.stageId, input.status),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: teacherQueryKeys.studentPractice(studentId) });
      notify("Статус этапа обновлён.");
    },
    onError: (error: unknown) => notify(errorMessage(error), "error"),
  });

  const setTaskStatusMutation = useMutation({
    mutationFn: (input: { taskId: string; status: string }) => teacherApi.setTaskStatus(input.taskId, input.status),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: teacherQueryKeys.tasks(studentId) });
      void queryClient.invalidateQueries({ queryKey: teacherQueryKeys.studentPractice(studentId) });
    },
    onError: (error: unknown) => notify(errorMessage(error), "error"),
  });

  const commentTaskMutation = useMutation({
    mutationFn: (input: { taskId: string; summary: string }) => teacherApi.commentTask(input.taskId, input.summary),
    onSuccess: () => notify("Комментарий к заданию сохранён."),
    onError: (error: unknown) => notify(errorMessage(error), "error"),
  });

  const saveAssessmentMutation = useMutation({
    mutationFn: (input: { grade: string | null; result: string; date: string; comment: string | null }) =>
      teacherApi.saveAssessment(studentId, input),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: teacherQueryKeys.studentPractice(studentId) });
      notify("Результат аттестации зафиксирован.");
    },
    onError: (error: unknown) => notify(errorMessage(error), "error"),
  });

  const detail = detailQuery.data;
  const tasks = tasksQuery.data ?? [];

  if (detailQuery.isError) {
    return <ErrorState message={errorMessage(detailQuery.error)} onRetry={() => void detailQuery.refetch()} />;
  }
  if (detailQuery.isPending || !detail) {
    return <LoadingScreen />;
  }

  return (
    <>
      <Link
        href={`/teacher/practices/${teacherPracticeId}/students`}
        className="inline-flex w-fit items-center gap-1.5 text-[13px] font-medium text-muted hover:text-primary"
      >
        <ArrowLeft size={15} /> К списку студентов
      </Link>

      <PageHeader
        title={detail.practiceName}
        subtitle={`${detail.moduleCode} · ${detail.moduleName}`}
        actions={<StatusPill label={detail.statusLabel} tone={participantTone(detail.status)} />}
      />

      <Card>
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_280px]">
          <div>
            <div className="flex items-start gap-4">
              <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-xl bg-primary text-white">
                <BriefcaseBusiness size={24} />
              </div>
              <div className="min-w-0">
                <div className="text-[12px] text-muted">{detail.practiceType}</div>
                <h2 className="mt-1 text-[20px] font-semibold text-ink">{detail.practiceName}</h2>
                <p className="mt-1 text-[13px] text-muted">
                  {detail.specialtyCode} · {detail.specialtyName}
                </p>
              </div>
            </div>

            <div className="mt-6 grid grid-cols-1 gap-x-6 gap-y-4 sm:grid-cols-2">
              <Info icon={CalendarDays} label="Сроки практики" value={`${formatDate(detail.dateStart)} — ${formatDate(detail.dateEnd)}`} />
              <Info icon={Building2} label="Организация" value={detail.organization.name} />
              <Info icon={BriefcaseBusiness} label="Руководитель от организации" value={detail.organizationSupervisor.fullName} />
              <Info icon={Award} label="Руководитель от учебного учреждения" value={detail.collegeSupervisor.fullName} />
            </div>
          </div>

          <div className="rounded-xl border border-line bg-[#FAFCFF] p-5">
            <div className="text-[12px] text-muted">Текущий период учебного плана</div>
            <div className="mt-2 text-[15px] font-semibold text-ink">{detail.currentStage?.name ?? "—"}</div>
            <dl className="mt-4 space-y-2 text-[12px]">
              <div className="flex justify-between">
                <dt className="text-muted">Этапы</dt>
                <dd className="font-medium text-ink">
                  {detail.stagesCompleted}/{detail.stagesTotal}
                </dd>
              </div>
              <div className="flex justify-between">
                <dt className="text-muted">Часы</dt>
                <dd className="font-medium text-ink">
                  {detail.completedHours}/{detail.plannedHours}
                </dd>
              </div>
              <div className="flex justify-between">
                <dt className="text-muted">Документы приняты</dt>
                <dd className="font-medium text-ink">
                  {detail.documentsAccepted}/{detail.documentsTotal}
                </dd>
              </div>
              <div className="flex justify-between">
                <dt className="text-muted">Невыполненные требования</dt>
                <dd className={`font-medium ${detail.documentsOutstanding > 0 ? "text-warning" : "text-ink"}`}>
                  {detail.documentsOutstanding}
                </dd>
              </div>
            </dl>
          </div>
        </div>
      </Card>

      <div className="grid grid-cols-1 gap-5 xl:grid-cols-[minmax(0,1fr)_320px]">
        <Card className="min-w-0">
          <div className="card-header">
            <div>
              <h2 className="section-title">Этапы практики</h2>
              <p className="section-subtitle">Периоды этапов, часы и документы</p>
            </div>
          </div>
          <div className="flex flex-col gap-4">
            {detail.stages.map((stage) => (
              <StageCard
                key={stage.id}
                stageName={stage.name}
                status={stage.status}
                statusLabel={stage.statusLabel}
                isCurrent={detail.currentStage?.id === stage.id}
                isOverdue={stage.isOverdue}
                hasProblems={stage.hasProblems}
                plannedEnd={stage.plannedEnd}
                completedHours={stage.completedHours}
                plannedHours={stage.plannedHours}
                onSetStatus={(status) => setStageStatusMutation.mutate({ stageId: stage.id, status })}
                pending={setStageStatusMutation.isPending}
              />
            ))}
          </div>
        </Card>

        <div className="flex flex-col gap-5">
          <Card>
            <div className="card-header">
              <h2 className="section-title">Задание</h2>
              {detail.assignment && (
                <Link href="/teacher/assignments" className="text-[13px] font-semibold text-primary hover:text-primary-hover">
                  К заданиям
                </Link>
              )}
            </div>
            {detail.assignment ? (
              <div className="flex flex-col gap-3">
                <div>
                  <div className="text-[14px] font-semibold text-ink">{detail.assignment.title}</div>
                  <div className="text-[12px] text-muted">Версия шаблона: v{detail.assignment.templateVersion}</div>
                </div>
                <div className="text-[13px] text-muted whitespace-pre-line">{detail.assignment.instructorContent || "—"}</div>
                <div>
                  <div className="text-[12px] font-medium text-muted">Требования</div>
                  <div className="text-[13px] text-ink whitespace-pre-line">{detail.assignment.requirements || "—"}</div>
                </div>
                <div className="text-[12px] text-muted">
                  Отчёт студента: {detail.assignment.reportSubmittedAt ? `отправлен ${formatDateTime(detail.assignment.reportSubmittedAt)}` : detail.assignment.reportUpdatedAt ? `черновик от ${formatDateTime(detail.assignment.reportUpdatedAt)}` : "не заполнен"}
                </div>
              </div>
            ) : (
              <EmptyState icon={BookOpen} title="Задание не назначено" />
            )}
          </Card>

          <AssessmentCard
            participantId={studentId}
            assessment={detail.assessment}
            pending={saveAssessmentMutation.isPending}
            onSave={(input) => saveAssessmentMutation.mutate(input)}
          />
        </div>
      </div>

      <Card className="min-w-0">
        <div className="card-header">
          <div>
            <h2 className="section-title">Задания на практику</h2>
            <p className="section-subtitle">Статусы выполнения и комментарии преподавателя</p>
          </div>
        </div>
        {tasksQuery.isPending ? (
          <SkeletonCard lines={2} />
        ) : tasks.length === 0 ? (
          <EmptyState icon={ClipboardList} title="Задания не найдены" />
        ) : (
          <div className="flex flex-col gap-4">
            {tasks.map((task) => (
              <TaskTeacherCard
                key={task.id}
                task={task}
                commentPending={commentTaskMutation.isPending}
                onComment={(input) => commentTaskMutation.mutate(input)}
                onStatusChange={(input) => setTaskStatusMutation.mutate(input)}
              />
            ))}
          </div>
        )}
      </Card>
    </>
  );
}

function StageCard({
  stageName,
  status,
  statusLabel,
  isCurrent,
  isOverdue,
  hasProblems,
  plannedEnd,
  completedHours,
  plannedHours,
  onSetStatus,
  pending,
}: {
  stageName: string;
  status: string;
  statusLabel: string;
  isCurrent: boolean;
  isOverdue: boolean;
  hasProblems: boolean;
  plannedEnd: string | null;
  completedHours: number;
  plannedHours: number;
  onSetStatus: (status: string) => void;
  pending: boolean;
}) {
  const tone = hasProblems || isOverdue ? "danger" : stageTone(status);
  return (
    <div className={`rounded-xl border p-4 ${isCurrent ? "border-primary bg-[#FAFCFF]" : "border-line"}`}>
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-[12px] font-semibold uppercase tracking-wide text-primary">Учебный план</span>
            <StatusPill label={statusLabel} tone={tone} />
            {isCurrent && <StatusPill label="Текущий этап" tone="success" dot={false} />}
            {isOverdue && <StatusPill label="Просрочен" tone="danger" dot={false} />}
          </div>
          <h3 className="mt-1 text-[15px] font-semibold text-ink">{stageName}</h3>
        </div>
        <div className="text-right text-[12px] text-muted">
          <div>
            Часы: {completedHours}/{plannedHours}
          </div>
          <div className="mt-1">{plannedEnd ? `До: ${formatDate(plannedEnd)}` : "Сроки не заданы"}</div>
        </div>
      </div>
      <div className="mt-4 flex flex-wrap gap-2">
        {status !== "inProgress" && (
          <Button variant="secondary" size="sm" disabled={pending} onClick={() => onSetStatus("inProgress")}>
            <Play size={15} /> Сделать текущим
          </Button>
        )}
        {status !== "completed" ? (
          <Button variant="primary" size="sm" disabled={pending} onClick={() => onSetStatus("completed")}>
            <CheckCircle2 size={15} /> Завершить этап
          </Button>
        ) : (
          <Button variant="ghost" size="sm" disabled={pending} onClick={() => onSetStatus("inProgress")}>
            <Play size={15} /> Вернуть в работу
          </Button>
        )}
        {status !== "notStarted" && (
          <Button variant="ghost" size="sm" disabled={pending} onClick={() => onSetStatus("notStarted")}>
            Запланировать
          </Button>
        )}
      </div>
    </div>
  );
}

function TaskTeacherCard({
  task,
  commentPending,
  onComment,
  onStatusChange,
}: {
  task: TaskItem;
  commentPending: boolean;
  onComment: (input: { taskId: string; summary: string }) => void;
  onStatusChange: (input: { taskId: string; status: string }) => void;
}) {
  const [comment, setComment] = useState(task.teacherComment ?? "");
  return (
    <div className="rounded-xl border border-line p-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <h3 className="text-[15px] font-semibold text-ink">{task.title}</h3>
        <StatusPill label={task.statusLabel} tone={taskTone(task.status)} />
      </div>
      {task.description && <p className="mt-2 text-[13px] text-muted">{task.description}</p>}
      <div className="mt-3 text-[12px] text-muted">
        Срок: {formatDate(task.deadline)} · {task.isGroup ? "Групповое задание" : "Индивидуальное задание"}
      </div>
      <div className="mt-3 flex flex-wrap items-center gap-2">
        <input
          className="input max-w-sm"
          value={comment}
          placeholder="Комментарий преподавателя"
          aria-label="Комментарий преподавателя"
          onChange={(event) => setComment(event.target.value)}
        />
        <Button
          variant="secondary"
          size="sm"
          disabled={commentPending}
          onClick={() => comment.trim() && onComment({ taskId: task.id, summary: comment.trim() })}
        >
          <Send size={14} /> Отправить
        </Button>
        <select
          className="input max-w-[180px]"
          value={task.status}
          aria-label="Статус задания"
          onChange={(event) => onStatusChange({ taskId: task.id, status: event.target.value })}
        >
          <option value="assigned">Назначено</option>
          <option value="inProgress">В процессе</option>
          <option value="submitted">На проверке</option>
          <option value="accepted">Принято</option>
          <option value="returned">Возвращено</option>
        </select>
      </div>
    </div>
  );
}

function Info({ icon: Icon, label, value }: { icon: typeof CalendarDays; label: string; value: string }) {
  return (
    <div className="flex items-start gap-3">
      <Icon size={17} className="mt-0.5 shrink-0 text-primary" />
      <div className="min-w-0">
        <div className="text-[12px] text-muted">{label}</div>
        <div className="mt-0.5 text-[13px] font-medium text-ink break-words">{value}</div>
      </div>
    </div>
  );
}

function AssessmentCard({
  participantId,
  assessment,
  pending,
  onSave,
}: {
  participantId: string;
  assessment: import("@/lib/types").AssessmentInfo | null;
  pending: boolean;
  onSave: (input: { grade: string | null; result: string; date: string; comment: string | null }) => void;
}) {
  const [grade, setGrade] = useState<string>(assessment?.grade ?? "");
  const [result, setResult] = useState<string>(assessment?.result ?? "passed");
  const [date, setDate] = useState<string>(assessment?.date ?? "");
  const [comment, setComment] = useState<string>(assessment?.comment ?? "");

  return (
    <Card>
      <div className="card-header">
        <div>
          <h2 className="section-title">Аттестация</h2>
          <p className="section-subtitle">Выставление оценки и фиксация результата</p>
        </div>
      </div>
      {assessment ? (
        <div className="mb-4 flex items-start gap-4 rounded-xl bg-success-soft/40 p-4">
          <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-success-soft text-success">
            <Award size={22} />
          </div>
          <div>
            <div className="text-[24px] font-bold leading-none text-ink">{assessment.grade ?? "—"}</div>
            <div className="mt-2 text-[13px] font-medium text-ink">{assessment.resultLabel}</div>
            {assessment.date && <div className="mt-1 text-[12px] text-muted">{formatDate(assessment.date)}</div>}
            {assessment.comment && <p className="mt-2 text-[12px] text-muted">{assessment.comment}</p>}
          </div>
        </div>
      ) : (
        <EmptyState icon={Award} title="Аттестация не проводилась" />
      )}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <div>
          <label className="label" htmlFor={`teacher-grade-${participantId}`}>Оценка</label>
          <select id={`teacher-grade-${participantId}`} className="input" value={grade} onChange={(e) => setGrade(e.target.value)}>
            <option value="">Не указана</option>
            <option value="5">5 — отлично</option>
            <option value="4">4 — хорошо</option>
            <option value="3">3 — удовлетворительно</option>
            <option value="2">2 — неудовлетворительно</option>
            <option value="зачтено">Зачтено</option>
            <option value="не зачтено">Не зачтено</option>
          </select>
        </div>
        <div>
          <label className="label" htmlFor={`teacher-result-${participantId}`}>Результат</label>
          <select id={`teacher-result-${participantId}`} className="input" value={result} onChange={(e) => setResult(e.target.value)}>
            <option value="passed">Аттестован</option>
            <option value="failed">Не сдал</option>
          </select>
        </div>
        <div>
          <label className="label" htmlFor={`teacher-date-${participantId}`}>Дата аттестации</label>
          <input id={`teacher-date-${participantId}`} className="input" type="date" value={date} onChange={(e) => setDate(e.target.value)} />
        </div>
        <div>
          <label className="label" htmlFor={`teacher-comment-${participantId}`}>Комментарий</label>
          <input id={`teacher-comment-${participantId}`} className="input" value={comment} onChange={(e) => setComment(e.target.value)} />
        </div>
      </div>
      <div className="mt-4">
        <Button
          variant="primary"
          disabled={pending}
          onClick={() =>
            onSave({
              grade: grade || null,
              result,
              date,
              comment: comment.trim() || null,
            })
          }
        >
          Зафиксировать результат
        </Button>
      </div>
    </Card>
  );
}
