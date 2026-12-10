"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, BriefcaseBusiness, Building2, CalendarDays, FileText, FileUp, GraduationCap, Plus, Trash2 } from "lucide-react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useState, type FormEvent } from "react";
import { teacherApi, teacherQueryKeys, errorMessage, type TeacherStageRequirement } from "@/lib/api";
import { useToast } from "@/components/ToastProvider";
import { Modal } from "@/components/Modal";
import { Button, Card, EmptyState, ErrorState, LoadingScreen, PageHeader, SkeletonCard, StatusPill } from "@/components/ui";
import { formatDate } from "@/lib/format";

export function TeacherPracticeDetailView() {
  const params = useParams<{ teacherPracticeId: string }>();
  const teacherPracticeId = params.teacherPracticeId;
  const queryClient = useQueryClient();
  const { notify } = useToast();
  const [documentStageId, setDocumentStageId] = useState<string | null>(null);
  const [templateStageId, setTemplateStageId] = useState<string | null>(null);

  const practicesQuery = useQuery({ queryKey: teacherQueryKeys.practices, queryFn: teacherApi.practices });
  const studentsQuery = useQuery({
    queryKey: teacherQueryKeys.practiceStudents(teacherPracticeId),
    queryFn: () => teacherApi.practiceStudents(teacherPracticeId),
  });
  const detailQuery = useQuery({
    queryKey: teacherQueryKeys.practiceDetail(teacherPracticeId),
    queryFn: () => teacherApi.practiceDetail(teacherPracticeId),
  });
  const requirementsQuery = useQuery({
    queryKey: teacherQueryKeys.practiceRequirements(teacherPracticeId),
    queryFn: () => teacherApi.practiceRequirements(teacherPracticeId),
  });

  const refresh = async () => {
    await queryClient.invalidateQueries({ queryKey: teacherQueryKeys.practiceRequirements(teacherPracticeId) });
    await queryClient.invalidateQueries({ queryKey: teacherQueryKeys.practiceStudents(teacherPracticeId) });
    await queryClient.invalidateQueries({ queryKey: teacherQueryKeys.documents });
  };

  const addRequirement = useMutation({
    mutationFn: (input: { stageId: string; name: string; isRequired: boolean }) =>
      teacherApi.addPracticeRequirement(teacherPracticeId, input.stageId, {
        name: input.name,
        isRequired: input.isRequired,
      }),
    onSuccess: async () => {
      setDocumentStageId(null);
      await refresh();
      notify("Документ добавлен в комплект этапа.");
    },
    onError: (error: unknown) => notify(errorMessage(error), "error"),
  });

  const removeRequirement = useMutation({
    mutationFn: (requirement: TeacherStageRequirement) =>
      teacherApi.removePracticeRequirement(teacherPracticeId, requirement.stageId ?? "", requirement.id),
    onSuccess: async () => {
      await refresh();
      notify("Документ исключён из комплекта.");
    },
    onError: (error: unknown) => notify(errorMessage(error), "error"),
  });

  const uploadTemplate = useMutation({
    mutationFn: async (input: { stageId: string; name: string; file: File }) => {
      const detail = detailQuery.data;
      if (!detail) throw new Error("Практика не загружена.");
      await teacherApi.uploadDocumentTemplate(input.file, {
        name: input.name,
        practiceTypeId: detail.practice.practiceTypeId,
        professionalModule: detail.practice.professionalModule,
        activate: true,
      });
      await teacherApi.addPracticeRequirement(teacherPracticeId, input.stageId, {
        name: input.name,
        isRequired: true,
      });
    },
    onSuccess: async () => {
      setTemplateStageId(null);
      await refresh();
      notify("Шаблон загружен и добавлен в комплект этапа.");
    },
    onError: (error: unknown) => notify(errorMessage(error), "error"),
  });

  if (practicesQuery.isError) {
    return <ErrorState message={errorMessage(practicesQuery.error)} onRetry={() => void practicesQuery.refetch()} />;
  }
  if (practicesQuery.isPending || !practicesQuery.data) {
    return <LoadingScreen />;
  }

  const practice = practicesQuery.data.items.find((item) => item.teacherPracticeId === teacherPracticeId) ?? null;
  const students = studentsQuery.data ?? [];
  const stages = detailQuery.data?.stages ?? [];
  const requirements = requirementsQuery.data ?? [];
  const currentTemplateStage = stages.find((stage) => stage.id === templateStageId);

  return (
    <>
      <Link
        href="/teacher/practices"
        className="inline-flex w-fit items-center gap-1.5 text-[13px] font-medium text-muted hover:text-primary"
      >
        <ArrowLeft size={15} /> К списку практик
      </Link>

      <PageHeader
        title={practice?.practiceName ?? "Практика"}
        subtitle={practice ? `${practice.moduleCode} · ${practice.moduleName}` : undefined}
        actions={practice ? <StatusPill label={practice.statusLabel} tone={practice.status === "completed" ? "success" : "info"} /> : undefined}
      />

      <Card>
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_280px]">
          <div>
            <div className="flex items-start gap-4">
              <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-xl bg-primary text-white">
                <BriefcaseBusiness size={24} />
              </div>
              <div className="min-w-0">
                <div className="text-[12px] text-muted">{practice?.practiceType}</div>
                <h2 className="mt-1 text-[20px] font-semibold text-ink">{practice?.practiceName}</h2>
                <p className="mt-1 text-[13px] text-muted">
                  {practice?.specialtyCode} · {practice?.specialtyName}
                </p>
              </div>
            </div>

            <div className="mt-6 grid grid-cols-1 gap-x-6 gap-y-4 sm:grid-cols-2">
              <Info icon={CalendarDays} label="Сроки практики" value={practice ? `${formatDate(practice.dateStart)} — ${formatDate(practice.dateEnd)}` : "—"} />
              <Info icon={Building2} label="Организация" value={practice?.organization ?? "—"} />
              <Info icon={GraduationCap} label="Руководитель" value={practice ? `${practice.moduleCode}` : "—"} />
            </div>
          </div>

          <div className="rounded-xl border border-line bg-[#FAFCFF] p-5">
            <div className="text-[12px] text-muted">Студентов</div>
            <div className="mt-2 text-[15px] font-semibold text-ink">{students.length}</div>
            <div className="mt-4 text-[12px] text-muted">Документов на проверке: {practice?.documentsAwaitingReview ?? 0}</div>
            <div className="mt-1 text-[12px] text-muted">Прогресс: {practice?.progressPercent ?? 0}%</div>
          </div>
        </div>
      </Card>

      <Card className="min-w-0">
        <div className="card-header flex-wrap gap-3">
          <div>
            <h2 className="section-title">Этапы практики</h2>
            <p className="section-subtitle">Каждый этап — отдельная практика со своими сроками и комплектом документов</p>
          </div>
          <div className="flex flex-wrap gap-2">
            <Button
              variant="primary"
              icon={Plus}
              disabled={stages.length === 0}
              onClick={() => setDocumentStageId(stages[0]?.id ?? null)}
            >
              Добавить документ
            </Button>
            <Button
              variant="secondary"
              icon={FileUp}
              disabled={stages.length === 0}
              onClick={() => setTemplateStageId(stages[0]?.id ?? null)}
            >
              Добавить шаблон
            </Button>
          </div>
        </div>
        {detailQuery.isPending ? (
          <SkeletonCard lines={3} />
        ) : stages.length === 0 ? (
          <EmptyState icon={CalendarDays} title="Этапы не заданы" />
        ) : (
          <div className="flex flex-col gap-4">
            {stages.map((stage) => {
              const stageRequirements = requirements.filter((item) => item.stageId === stage.id);
              return (
                <div key={stage.id} className="rounded-xl border border-line p-4">
                  <div className="flex flex-wrap items-start justify-between gap-3">
                    <div>
                      <div className="text-[12px] font-semibold uppercase tracking-wide text-primary">{stageCode(practice, stage.order)}</div>
                      <h3 className="mt-1 text-[15px] font-semibold text-ink">{stage.name}</h3>
                      <div className="mt-1 text-[12px] text-muted">
                        {stage.plannedStart || stage.plannedEnd
                          ? `${formatDate(stage.plannedStart)} — ${formatDate(stage.plannedEnd)}`
                          : "Сроки не заданы"}
                        {stage.plannedHours ? ` · ${stage.plannedHours} ч` : ""}
                      </div>
                    </div>
                    <div className="flex flex-wrap gap-2">
                      <Button variant="ghost" size="sm" icon={Plus} onClick={() => setDocumentStageId(stage.id)}>
                        Документ
                      </Button>
                      <Button variant="ghost" size="sm" icon={FileUp} onClick={() => setTemplateStageId(stage.id)}>
                        Шаблон
                      </Button>
                    </div>
                  </div>
                  <div className="mt-3 flex flex-col gap-2">
                    {stageRequirements.length === 0 ? (
                      <div className="text-[13px] text-muted">Комплект документов пока не задан.</div>
                    ) : (
                      stageRequirements.map((requirement) => (
                        <div key={requirement.id} className="flex items-center justify-between gap-3 rounded-lg bg-[#FAFCFF] px-3 py-2">
                          <div className="flex min-w-0 items-center gap-2">
                            <FileText size={15} className="shrink-0 text-primary" />
                            <span className="truncate text-[13px] font-medium text-ink">{requirement.name}</span>
                            <span className="text-[12px] text-muted">{requirement.isRequired ? "обязательный" : "необязательный"}</span>
                          </div>
                          <button
                            type="button"
                            className="icon-btn text-danger"
                            title="Исключить документ"
                            aria-label={`Исключить ${requirement.name}`}
                            disabled={removeRequirement.isPending || !requirement.stageId}
                            onClick={() => removeRequirement.mutate(requirement)}
                          >
                            <Trash2 size={15} />
                          </button>
                        </div>
                      ))
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </Card>

      <Card className="min-w-0">
        <div className="card-header">
          <div>
            <h2 className="section-title">Студенты практики</h2>
            <p className="section-subtitle">Список участников, текущий этап и статус</p>
          </div>
        </div>
        {studentsQuery.isPending ? (
          <SkeletonCard lines={3} />
        ) : students.length === 0 ? (
          <EmptyState icon={BriefcaseBusiness} title="Студенты не найдены" />
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Студент</th>
                  <th>Организация</th>
                  <th>Этап</th>
                  <th>Статус</th>
                  <th className="actions">Действие</th>
                </tr>
              </thead>
              <tbody>
                {students.map((student) => (
                  <tr key={student.participantId}>
                    <td>
                      <Link href={`/teacher/practices/${teacherPracticeId}/students/${student.participantId}`} className="font-medium hover:text-primary">
                        {student.studentName}
                      </Link>
                      <div className="mt-0.5 text-[12px] text-muted">{student.group}</div>
                    </td>
                    <td className="text-[13px]">{student.organization}</td>
                    <td className="text-[13px] text-muted">{student.stage ?? "—"}</td>
                    <td>
                      <StatusPill label={student.statusLabel} tone={student.status === "completed" ? "success" : "info"} />
                    </td>
                    <td className="actions">
                      <Link href={`/teacher/practices/${teacherPracticeId}/students/${student.participantId}`} className="btn btn-ghost btn-sm">
                        Карточка
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      {documentStageId && (
        <AddDocumentModal
          stages={stages}
          initialStageId={documentStageId}
          pending={addRequirement.isPending}
          onClose={() => setDocumentStageId(null)}
          onSubmit={(input) => addRequirement.mutate(input)}
        />
      )}
      {templateStageId && (
        <AddTemplateModal
          stage={currentTemplateStage}
          pending={uploadTemplate.isPending}
          onClose={() => setTemplateStageId(null)}
          onSubmit={(input) => uploadTemplate.mutate({ ...input, stageId: templateStageId })}
        />
      )}
    </>
  );
}

function AddDocumentModal({
  stages,
  initialStageId,
  pending,
  onClose,
  onSubmit,
}: {
  stages: { id: string; name: string; order: number }[];
  initialStageId: string;
  pending: boolean;
  onClose: () => void;
  onSubmit: (input: { stageId: string; name: string; isRequired: boolean }) => void;
}) {
  const [stageId, setStageId] = useState(initialStageId);
  const [name, setName] = useState("");
  const [isRequired, setIsRequired] = useState(true);
  return (
    <Modal
      open
      onClose={onClose}
      title="Добавить документ в комплект этапа"
      footer={
        <div className="flex items-center gap-2">
          <Button variant="secondary" onClick={onClose}>Отмена</Button>
          <Button variant="primary" disabled={pending || !name.trim()} onClick={() => onSubmit({ stageId, name: name.trim(), isRequired })}>
            Сохранить
          </Button>
        </div>
      }
    >
      <div className="flex flex-col gap-4">
        <label className="label">
          Этап
          <select className="input mt-1" value={stageId} onChange={(event) => setStageId(event.target.value)}>
            {stages.map((stage) => (
              <option key={stage.id} value={stage.id}>{stage.order}. {stage.name}</option>
            ))}
          </select>
        </label>
        <label className="label">
          Название документа *
          <input className="input mt-1" value={name} onChange={(event) => setName(event.target.value)} placeholder="Например, Справка-вызов" />
        </label>
        <label className="flex items-center gap-2 text-[13px] text-ink">
          <input type="checkbox" checked={isRequired} onChange={(event) => setIsRequired(event.target.checked)} />
          Обязательный документ
        </label>
      </div>
    </Modal>
  );
}

function AddTemplateModal({
  stage,
  pending,
  onClose,
  onSubmit,
}: {
  stage?: { id: string; name: string; order: number };
  pending: boolean;
  onClose: () => void;
  onSubmit: (input: { name: string; file: File }) => void;
}) {
  const [name, setName] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (!name.trim() || !file) return;
    onSubmit({ name: name.trim(), file });
  };
  return (
    <Modal
      open
      onClose={onClose}
      title="Добавить шаблон документа"
      footer={
        <div className="flex items-center gap-2">
          <Button variant="secondary" onClick={onClose}>Отмена</Button>
          <Button variant="primary" type="submit" form="template-form" disabled={pending || !name.trim() || !file}>
            Загрузить
          </Button>
        </div>
      }
    >
      <form id="template-form" className="flex flex-col gap-4" onSubmit={handleSubmit}>
        <div className="rounded-lg bg-[#FAFCFF] px-3 py-2 text-[13px] text-muted">
          Этап: {stage ? `${stage.order}. ${stage.name}` : "—"}
        </div>
        <label className="label">
          Название документа *
          <input className="input mt-1" value={name} onChange={(event) => setName(event.target.value)} placeholder="Например, Справка-вызов" />
        </label>
        <label className="label">
          Файл DOCX *
          <input
            className="input mt-1"
            type="file"
            accept=".docx"
            required
            onChange={(event) => setFile(event.target.files?.[0] ?? null)}
          />
        </label>
        <p className="text-[12px] text-muted">Шаблон будет опубликован и добавлен в комплект выбранного этапа.</p>
      </form>
    </Modal>
  );
}

function stageCode(practice: { practiceType: string; moduleCode: string } | null, order: number): string {
  if (!practice) return String(order);
  const prefix = practice.practiceType.startsWith("Учебная") ? "УП" : "ПП";
  const digits = practice.moduleCode.match(/\d+/)?.[0]?.padStart(2, "0") ?? "01";
  return `${prefix}${digits}.${String(order).padStart(2, "0")}`;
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
