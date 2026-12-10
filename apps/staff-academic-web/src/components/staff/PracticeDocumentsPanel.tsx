"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { FileText, FileUp, Plus, Trash2 } from "lucide-react";
import { useState, type FormEvent } from "react";
import { staffRequest, text, type Row } from "@/lib/staff-api";
import { StaffModal } from "./StaffForm";

type Requirement = {
  id: string;
  documentTypeId: string;
  name: string;
  isRequired: boolean;
  order: number;
  stageOrder: number | null;
  stageId: string | null;
  stageName: string | null;
  stageCode: string | null;
};

export function PracticeDocumentsPanel({
  practiceId,
  practiceTypeId,
  professionalModule,
  stages,
}: {
  practiceId: string;
  practiceTypeId: string | null;
  professionalModule: string | null;
  stages: Row[];
}) {
  const cache = useQueryClient();
  const [documentStageId, setDocumentStageId] = useState<string | null>(null);
  const [templateStageId, setTemplateStageId] = useState<string | null>(null);
  const query = useQuery({
    queryKey: ["staff", "practice-requirements", practiceId],
    queryFn: () => staffRequest<Requirement[]>(`practices/${practiceId}/document-requirements`),
  });
  const requirements = query.data ?? [];
  const refresh = () => cache.invalidateQueries({ queryKey: ["staff"] });

  const addDocument = useMutation({
    mutationFn: (input: { stageId: string; name: string; isRequired: boolean }) =>
      staffRequest(`practices/${practiceId}/stages/${input.stageId}/document-requirements`, "POST", {
        name: input.name,
        isRequired: input.isRequired,
        order: 1,
      }),
    onSuccess: async () => {
      setDocumentStageId(null);
      await refresh();
    },
  });
  const addTemplate = useMutation({
    mutationFn: async (input: { stageId: string; name: string; file: File }) => {
      const form = new FormData();
      form.set("file", input.file);
      form.set(
        "metadata",
        JSON.stringify({
          name: input.name,
          documentTypeName: input.name,
          practiceTypeId,
          professionalModule,
          activate: true,
        }),
      );
      await staffRequest("document-templates", "POST", form);
      await staffRequest(`practices/${practiceId}/stages/${input.stageId}/document-requirements`, "POST", {
        name: input.name,
        isRequired: true,
        order: 1,
      });
    },
    onSuccess: async () => {
      setTemplateStageId(null);
      await refresh();
    },
  });
  const remove = useMutation({
    mutationFn: (requirement: Requirement) =>
      staffRequest(
        `practices/${practiceId}/stages/${requirement.stageId}/document-requirements/${requirement.id}`,
        "DELETE",
      ),
    onSuccess: refresh,
  });

  const error = query.error ?? addDocument.error ?? addTemplate.error ?? remove.error;

  return (
    <section className="staff-section">
      <div className="staff-section-heading">
        <div>
          <h2>Комплект документов по этапам</h2>
          <p className="text-muted">Набор документов задаёт преподаватель или учебная часть</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <button
            className="btn btn-primary"
            disabled={!stages.length}
            onClick={() => setDocumentStageId(text(stages[0]?.id))}
          >
            <Plus size={16} /> Добавить документ
          </button>
          <button
            className="btn btn-secondary"
            disabled={!stages.length}
            onClick={() => setTemplateStageId(text(stages[0]?.id))}
          >
            <FileUp size={16} /> Добавить шаблон
          </button>
        </div>
      </div>
      {error && <div className="staff-error" role="alert">{(error as Error).message}</div>}
      {query.isPending ? (
        <p className="text-muted">Загрузка комплекта…</p>
      ) : stages.length === 0 ? (
        <p className="text-muted">Сначала добавьте этапы практики.</p>
      ) : (
        <div className="flex flex-col gap-4">
          {stages.map((stage) => {
            const stageRequirements = requirements.filter((item) => item.stageId === stage.id);
            return (
              <div className="rounded-xl border border-line p-4" key={text(stage.id)}>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <div className="text-[12px] font-semibold uppercase tracking-wide text-primary">
                      Этап {text(stage.order).padStart(2, "0")}
                    </div>
                    <div className="text-[15px] font-semibold text-ink">{text(stage.name)}</div>
                  </div>
                  <div className="flex flex-wrap gap-2">
                    <button className="btn btn-ghost btn-sm" onClick={() => setDocumentStageId(text(stage.id))}>
                      <Plus size={15} /> Документ
                    </button>
                    <button className="btn btn-ghost btn-sm" onClick={() => setTemplateStageId(text(stage.id))}>
                      <FileUp size={15} /> Шаблон
                    </button>
                  </div>
                </div>
                <div className="mt-3 flex flex-col gap-2">
                  {stageRequirements.length === 0 ? (
                    <div className="text-[13px] text-muted">Комплект не задан.</div>
                  ) : (
                    stageRequirements.map((requirement) => (
                      <div className="flex items-center justify-between gap-3 rounded-lg bg-[#FAFCFF] px-3 py-2" key={requirement.id}>
                        <div className="flex min-w-0 items-center gap-2">
                          <FileText size={15} className="shrink-0 text-primary" />
                          <span className="truncate text-[13px] font-medium text-ink">{requirement.name}</span>
                          <span className="text-[12px] text-muted">
                            {requirement.isRequired ? "обязательный" : "необязательный"}
                          </span>
                        </div>
                        <button
                          className="icon-btn text-danger"
                          title="Исключить документ"
                          aria-label={`Исключить ${requirement.name}`}
                          disabled={remove.isPending || !requirement.stageId}
                          onClick={() => remove.mutate(requirement)}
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
      {documentStageId && (
        <DocumentModal
          stages={stages}
          initialStageId={documentStageId}
          pending={addDocument.isPending}
          close={() => setDocumentStageId(null)}
          save={(input) => addDocument.mutate(input)}
        />
      )}
      {templateStageId && (
        <TemplateModal
          stage={stages.find((stage) => stage.id === templateStageId)}
          pending={addTemplate.isPending}
          close={() => setTemplateStageId(null)}
          save={(input) => addTemplate.mutate({ ...input, stageId: templateStageId })}
        />
      )}
    </section>
  );
}

function DocumentModal({
  stages,
  initialStageId,
  pending,
  close,
  save,
}: {
  stages: Row[];
  initialStageId: string;
  pending: boolean;
  close: () => void;
  save: (input: { stageId: string; name: string; isRequired: boolean }) => void;
}) {
  const [stageId, setStageId] = useState(initialStageId);
  const [name, setName] = useState("");
  const [isRequired, setIsRequired] = useState(true);
  return (
    <StaffModal title="Добавить документ в комплект этапа" close={close}>
      <div className="staff-form-grid">
        <label>
          Этап
          <select value={stageId} onChange={(event) => setStageId(event.target.value)}>
            {stages.map((stage) => (
              <option key={text(stage.id)} value={text(stage.id)}>
                {text(stage.order)}. {text(stage.name)}
              </option>
            ))}
          </select>
        </label>
        <label>
          Название документа *
          <input value={name} onChange={(event) => setName(event.target.value)} placeholder="Например, Справка-вызов" />
        </label>
        <label className="staff-check staff-form-wide">
          <input type="checkbox" checked={isRequired} onChange={(event) => setIsRequired(event.target.checked)} />
          Обязательный документ
        </label>
      </div>
      <div className="staff-modal-actions">
        <button className="btn btn-secondary" onClick={close}>Отмена</button>
        <button className="btn btn-primary" disabled={pending || !name.trim()} onClick={() => save({ stageId, name: name.trim(), isRequired })}>
          Сохранить
        </button>
      </div>
    </StaffModal>
  );
}

function TemplateModal({
  stage,
  pending,
  close,
  save,
}: {
  stage?: Row;
  pending: boolean;
  close: () => void;
  save: (input: { name: string; file: File }) => void;
}) {
  const [name, setName] = useState("");
  const [file, setFile] = useState<File | null>(null);
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!name.trim() || !file) return;
    save({ name: name.trim(), file });
  };
  return (
    <StaffModal title="Добавить шаблон документа" close={close}>
      <form onSubmit={submit}>
        <div className="staff-form-grid">
          <div className="staff-form-wide rounded-lg bg-[#FAFCFF] px-3 py-2 text-[13px] text-muted">
            Этап: {stage ? `${text(stage.order)}. ${text(stage.name)}` : "—"}
          </div>
          <label className="staff-form-wide">
            Название документа *
            <input value={name} onChange={(event) => setName(event.target.value)} placeholder="Например, Справка-вызов" />
          </label>
          <label className="staff-form-wide">
            Файл DOCX *
            <input type="file" accept=".docx" required onChange={(event) => setFile(event.target.files?.[0] ?? null)} />
          </label>
        </div>
        <p className="text-[12px] text-muted">Шаблон будет опубликован и добавлен в комплект выбранного этапа.</p>
        <div className="staff-modal-actions">
          <button type="button" className="btn btn-secondary" onClick={close}>Отмена</button>
          <button type="submit" className="btn btn-primary" disabled={pending || !name.trim() || !file}>
            Загрузить
          </button>
        </div>
      </form>
    </StaffModal>
  );
}
