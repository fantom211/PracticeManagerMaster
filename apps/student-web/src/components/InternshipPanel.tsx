"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  Award,
  Building2,
  CalendarDays,
  FileText,
  GraduationCap,
  Mail,
  MapPin,
  Phone,
  Trash2,
  Upload,
  User,
} from "lucide-react";
import Link from "next/link";
import { useRef, useState } from "react";
import { useToast } from "@/components/ToastProvider";
import { Card, EmptyState, ErrorState, LoadingScreen, StatusPill } from "@/components/ui";
import { api, errorMessage, queryKeys } from "@/lib/api";
import { formatDate, formatDateTime, relativeDays } from "@/lib/format";
import { documentTone, participantTone, printTone } from "@/lib/statuses";
import type { StageDocumentDto } from "@/lib/types";

function dueInfo(dueDate: string | null) {
  if (!dueDate) return { label: "—", tone: "text-muted", urgent: false };
  const due = Date.parse(`${dueDate}T00:00:00Z`);
  const today = Date.parse(`${new Date().toISOString().slice(0, 10)}T00:00:00Z`);
  const daysLeft = Math.round((due - today) / 86_400_000);
  const tone =
    daysLeft <= 3 ? "text-danger font-semibold" : daysLeft <= 7 ? "text-warning font-medium" : "text-muted";
  return {
    label: `${formatDate(dueDate)} · ${relativeDays(daysLeft)}`,
    tone,
    urgent: daysLeft <= 7,
  };
}

export function InternshipPanel({ participantId, stageId }: { participantId: string; stageId?: string }) {
  const { notify } = useToast();
  const queryClient = useQueryClient();
  const query = useQuery({
    queryKey: queryKeys.internshipDetail(participantId),
    queryFn: () => api.internshipDetail(participantId),
  });

  const upload = useMutation({
    mutationFn: ({ documentId, file }: { documentId: string; file: File }) =>
      api.uploadVersion(documentId, file),
    onSuccess: () => {
      notify("Документ загружен.", "success");
      void queryClient.invalidateQueries({ queryKey: queryKeys.internshipDetail(participantId) });
      void queryClient.invalidateQueries({ queryKey: queryKeys.internships });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard });
      void queryClient.invalidateQueries({ queryKey: queryKeys.outstanding });
      void queryClient.invalidateQueries({ queryKey: queryKeys.documents });
    },
    onError: (error) => notify(errorMessage(error), "error"),
  });
  const remove = useMutation({
    mutationFn: (documentId: string) => api.deleteDocument(documentId),
    onSuccess: () => {
      notify("Документ удалён. Теперь его можно загрузить заново.", "success");
      void queryClient.invalidateQueries({ queryKey: queryKeys.internshipDetail(participantId) });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard });
      void queryClient.invalidateQueries({ queryKey: queryKeys.documents });
    },
    onError: (error) => notify(errorMessage(error), "error"),
  });

  if (query.isError) {
    return <ErrorState message={errorMessage(query.error)} onRetry={() => void query.refetch()} />;
  }
  if (query.isPending || !query.data) return <LoadingScreen />;

  const d = query.data;
  const selectedStage = d.stages.find((stage) => stage.id === stageId) ?? d.currentStage ?? d.stages[0] ?? null;
  const documents = selectedStage ? selectedStage.documents : d.otherDocuments;
  const documentsAccepted = documents.filter((document) => document.electronicStatus === "accepted").length;
  const emptyText =
    d.status === "notStarted"
      ? "Практика ещё не началась — документы появятся после её начала."
      : "Для этого этапа документы не назначены.";

  return (
    <div className="flex flex-col gap-5">
      <Card>
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="min-w-0">
            <div className="flex flex-wrap items-center gap-2">
              <span className="text-[13px] font-semibold text-primary">
                {d.moduleCode} · {d.practiceCode}
              </span>
              <StatusPill label={d.statusLabel} tone={participantTone(d.status)} />
              <span className="text-[12px] text-muted">{d.practiceType}</span>
            </div>
            <h2 className="mt-2 text-[20px] font-semibold leading-snug text-ink">{d.practiceName}</h2>
            <p className="mt-1 text-[13px] text-muted">
              {d.moduleName} · {d.specialtyCode} {d.specialtyName}
            </p>
          </div>
          <div className="text-right text-[12px] text-muted">
            <div className="flex items-center justify-end gap-1.5">
              <CalendarDays size={14} className="text-primary" />
              {formatDate(d.dateStart)} — {formatDate(d.dateEnd)}
            </div>
            {d.assessment?.grade && (
              <div className="mt-2 inline-flex items-center gap-1.5 font-semibold text-ink">
                <Award size={15} className="text-success" /> {d.assessment.grade}
              </div>
            )}
          </div>
        </div>

        <div className="mt-5 grid grid-cols-1 gap-x-6 gap-y-3 border-t border-line pt-5 sm:grid-cols-2 xl:grid-cols-3">
          <Info icon={Building2} label="Организация" value={d.organization.name} />
          <Info icon={MapPin} label="Адрес" value={d.organization.address || "—"} />
          <Info icon={Phone} label="Телефон" value={d.organization.phone || "—"} />
          <Info icon={Mail} label="Email" value={d.organization.email || "—"} />
          <Info icon={GraduationCap} label="Руководитель от колледжа" value={d.collegeSupervisor.fullName} />
          <Info icon={User} label="Руководитель от организации" value={d.organizationSupervisor.fullName} />
        </div>

        {d.assignment && (
          <div className="mt-4 rounded-lg bg-neutral-soft px-3 py-2 text-[12px] text-muted">
            Задание: <span className="font-medium text-ink">{d.assignment.title}</span>
            <Link href="/assignments" className="ml-2 font-semibold text-primary hover:text-primary-hover">
              открыть
            </Link>
          </div>
        )}
      </Card>

      <Card className="min-w-0">
        <div className="card-header">
          <div>
            <h2 className="section-title">Документы</h2>
            <p className="section-subtitle">{selectedStage ? `${d.practiceCode}.${String(selectedStage.order).padStart(2, "0")} · ${selectedStage.name}: сроки сдачи, статусы и действия по документам` : "Сроки сдачи, статусы и действия по документам практики"}</p>
          </div>
          <div className="text-[12px] text-muted">
            Принято {documentsAccepted} из {documents.length}
          </div>
        </div>

        {documents.length === 0 ? (
          <EmptyState icon={FileText} title="Документы не назначены" description={emptyText} />
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Документ</th>
                  <th>Статус</th>
                  <th>Печать</th>
                  <th>Срок сдачи</th>
                  <th>Комментарий</th>
                  <th className="actions">Действие</th>
                </tr>
              </thead>
              <tbody>
                {documents.map((document) => (
                  <DocumentRow
                    key={document.id}
                    document={document}
                    participantId={participantId}
                    uploading={upload.isPending && upload.variables?.documentId === document.id}
                    deleting={remove.isPending && remove.variables === document.id}
                    onUpload={(file) => upload.mutate({ documentId: document.id, file })}
                    onDelete={() => remove.mutate(document.id)}
                  />
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
    </div>
  );
}

function DocumentRow({
  document,
  participantId,
  uploading,
  deleting,
  onUpload,
  onDelete,
}: {
  document: StageDocumentDto;
  participantId: string;
  uploading: boolean;
  deleting: boolean;
  onUpload: (file: File) => void;
  onDelete: () => void;
}) {
  const inputRef = useRef<HTMLInputElement>(null);
  const notUploaded = document.electronicStatus === "notUploaded";
  const due = dueInfo(document.dueDate);

  return (
    <tr>
      <td>
        <div className="flex items-start gap-2">
          <FileText size={16} className="mt-0.5 shrink-0 text-muted" />
          <div className="min-w-0">
            <div className="font-medium text-ink">{document.name}</div>
            <div className="text-[12px] text-muted">
              {document.typeName}
              {document.isRequired ? " · обязательный" : ""}
            </div>
          </div>
        </div>
      </td>
      <td><StatusPill label={document.electronicStatusLabel} tone={documentTone(document.electronicStatus)} /></td>
      <td><StatusPill label={document.printStatusLabel} tone={printTone(document.printStatus)} dot={false} /></td>
      <td className={`whitespace-nowrap text-[13px] ${due.tone}`}>
        {due.label}
        {!notUploaded && !due.urgent && document.updatedAt && (
          <div className="text-[11px] text-muted">обновлён {formatDateTime(document.updatedAt)}</div>
        )}
      </td>
      <td className="max-w-[260px] text-[12px] text-muted">
        <CommentCell comment={document.teacherComment} />
      </td>
      <td className="actions">
        {notUploaded ? (
          <>
            <input
              ref={inputRef}
              type="file"
              className="hidden"
              accept=".docx,.pdf,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
              onChange={(event) => {
                const file = event.target.files?.[0];
                event.target.value = "";
                if (file) onUpload(file);
              }}
            />
            <button
              type="button"
              className="btn btn-primary btn-sm"
              disabled={uploading}
              onClick={() => inputRef.current?.click()}
            >
              <Upload size={15} /> {uploading ? "Загрузка…" : "Загрузить"}
            </button>
          </>
        ) : (
          <div className="flex flex-wrap justify-end gap-2">
            <Link href={`/documents/${document.id}?participantId=${participantId}`} className="btn btn-ghost btn-sm">Открыть</Link>
            {document.electronicStatus === "submitted" && (
              <button type="button" className="btn btn-danger btn-sm" disabled={deleting} onClick={() => {
                if (window.confirm("Удалить документ и загрузить его заново?")) onDelete();
              }}>
                <Trash2 size={14} /> {deleting ? "Удаление…" : "Удалить"}
              </button>
            )}
          </div>
        )}
      </td>
    </tr>
  );
}

function CommentCell({ comment }: { comment: string | null }) {
  const [open, setOpen] = useState(false);
  if (!comment) return <>—</>;
  return (
    <div className="relative max-w-[260px]">
      <button type="button" className="block max-w-full truncate text-left text-primary hover:underline" onClick={() => setOpen((value) => !value)}>
        {comment}
      </button>
      {open && <div className="absolute right-0 top-7 z-10 w-[min(360px,calc(100vw-3rem))] rounded-lg border border-line bg-white p-3 text-[12px] leading-relaxed text-ink shadow-lg">
        <div className="flex items-start justify-between gap-3"><span>{comment}</span><button type="button" className="text-muted hover:text-ink" aria-label="Закрыть комментарий" onClick={() => setOpen(false)}>×</button></div>
      </div>}
    </div>
  );
}

function Info({
  icon: Icon,
  label,
  value,
}: {
  icon: typeof CalendarDays;
  label: string;
  value: string;
}) {
  return (
    <div className="flex items-start gap-3">
      <Icon size={16} className="mt-0.5 shrink-0 text-primary" />
      <div className="min-w-0">
        <div className="text-[12px] text-muted">{label}</div>
        <div className="mt-0.5 break-words text-[13px] font-medium text-ink">{value}</div>
      </div>
    </div>
  );
}
