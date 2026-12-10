"use client";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import { FileUp } from "lucide-react";
import { useState, type FormEvent } from "react";
import { staffRequest } from "@/lib/staff-api";
import { StaffModal } from "./StaffForm";

export function PracticeTypeTemplateButton({ practiceTypeId }: { practiceTypeId: string }) {
  const cache = useQueryClient();
  const [open, setOpen] = useState(false);
  const [name, setName] = useState("");
  const [stageOrder, setStageOrder] = useState("1");
  const [file, setFile] = useState<File | null>(null);
  const [error, setError] = useState("");
  const mutation = useMutation({
    mutationFn: async () => {
      if (!file || !name.trim()) throw new Error("Укажите название и выберите DOCX.");
      const form = new FormData();
      form.set("file", file);
      form.set(
        "metadata",
        JSON.stringify({
          name: name.trim(),
          documentTypeName: name.trim(),
          practiceTypeId,
          activate: true,
        }),
      );
      await staffRequest("document-templates", "POST", form);
      await staffRequest(`practice-types/${practiceTypeId}/document-requirements`, "POST", {
        name: name.trim(),
        stageOrder: Number(stageOrder) || 1,
        order: 1,
        isRequired: true,
      });
    },
    onSuccess: async () => {
      setOpen(false);
      setName("");
      setFile(null);
      setError("");
      await cache.invalidateQueries({ queryKey: ["staff"] });
    },
    onError: (e: unknown) => setError((e as Error).message),
  });

  const submit = (event: FormEvent) => {
    event.preventDefault();
    setError("");
    mutation.mutate();
  };

  return (
    <>
      <button className="btn btn-secondary" onClick={() => setOpen(true)}>
        <FileUp size={16} /> Добавить шаблон
      </button>
      {open && (
        <StaffModal title="Добавить шаблон документа" close={() => setOpen(false)}>
          <form onSubmit={submit}>
            <div className="staff-form-grid">
              <label>
                Название документа *
                <input value={name} onChange={(event) => setName(event.target.value)} placeholder="Например, Справка-вызов" />
              </label>
              <label>
                Номер этапа *
                <input type="number" min={1} value={stageOrder} onChange={(event) => setStageOrder(event.target.value)} />
              </label>
              <label className="staff-form-wide">
                Файл DOCX *
                <input type="file" accept=".docx" required onChange={(event) => setFile(event.target.files?.[0] ?? null)} />
              </label>
            </div>
            {error && <div className="staff-error mt-4" role="alert">{error}</div>}
            <div className="staff-modal-actions">
              <button type="button" className="btn btn-secondary" onClick={() => setOpen(false)}>Отмена</button>
              <button type="submit" className="btn btn-primary" disabled={mutation.isPending || !name.trim() || !file}>
                Загрузить
              </button>
            </div>
          </form>
        </StaffModal>
      )}
    </>
  );
}
