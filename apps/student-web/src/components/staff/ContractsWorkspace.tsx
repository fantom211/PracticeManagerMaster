"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { Check, Plus, Search } from "lucide-react";
import {
  contractNumber,
  statusLabels,
  text,
  type Row,
  type Value,
} from "@/lib/staff/model";
import { recordFrom, staffRequest, toPage } from "@/lib/staff/client";
import { useStaffUser } from "./StaffShell";
import {
  Modal,
  StaffState,
  StaffTable,
  StaffTitle,
  useLookups,
} from "./StaffUI";

const dateInput = (date: Date) => date.toISOString().slice(0, 10);

export function ContractsWorkspace() {
  const user = useStaffUser();
  const router = useRouter();
  const cache = useQueryClient();
  const lookups = useLookups();
  const [search, setSearch] = useState("");
  const [open, setOpen] = useState(false);
  const query = useQuery({
    queryKey: ["staff", "contracts", search],
    queryFn: async () =>
      toPage(
        await staffRequest(
          `contracts?page=1&pageSize=100&search=${encodeURIComponent(search)}`,
        ),
      ),
    enabled: user.role === "admin",
  });
  return (
    <>
      <StaffTitle
        title="Договоры"
        actions={
          user.role === "admin" && (
            <button className="btn btn-primary" onClick={() => setOpen(true)}>
              <Plus size={16} />
              Новый договор
            </button>
          )
        }
      />
      <div className="staff-toolbar">
        <label className="staff-search-field">
          <Search size={16} />
          <input
            className="input period-search"
            aria-label="Поиск договоров"
            placeholder="Номер, ИНН или организация"
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
        </label>
      </div>
      <StaffState
        loading={query.isPending}
        error={query.error}
        empty={query.data?.items.length === 0}
      />
      {query.data && query.data.items.length > 0 && (
        <StaffTable
          rows={query.data.items}
          columns={[
            "number",
            "organizationId",
            "validFrom",
            "validTo",
            "status",
          ]}
          href={(contract) => `/staff/contracts/${contract.id}`}
        />
      )}
      {open && (
        <ContractCreateForm
          lookups={lookups.data}
          onClose={() => setOpen(false)}
          onCreated={async (contract) => {
            await cache.invalidateQueries({ queryKey: ["staff"] });
            setOpen(false);
            router.push(`/staff/contracts/${contract.id}`);
          }}
        />
      )}
    </>
  );
}

function ContractCreateForm({
  lookups,
  onClose,
  onCreated,
}: {
  lookups?: Record<string, Row[]>;
  onClose: () => void;
  onCreated: (contract: Row) => void | Promise<void>;
}) {
  const [number, setNumber] = useState(contractNumber());
  const [organizationId, setOrganizationId] = useState("");
  const [practiceId, setPracticeId] = useState("");
  const [startDate, setStartDate] = useState(dateInput(new Date()));
  const [endDate, setEndDate] = useState(() => {
    const date = new Date();
    date.setFullYear(date.getFullYear() + 1);
    return dateInput(date);
  });
  const [notes, setNotes] = useState("");
  const [participantIds, setParticipantIds] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const participants = (lookups?.participants ?? []).filter(
    (participant) => participant.practiceId === practiceId,
  );
  async function submit() {
    if (!organizationId) return setError("Выберите организацию.");
    if (!practiceId) return setError("Выберите практику договора.");
    if (!number.trim()) return setError("Укажите номер договора.");
    if (startDate && endDate && startDate > endDate)
      return setError("Дата окончания не может быть раньше даты начала.");
    setBusy(true);
    setError(null);
    try {
      const contract = recordFrom(
        await staffRequest<Record<string, Value>>("contracts", {
          method: "POST",
          body: JSON.stringify({
            number: number.trim(),
            organizationId,
            validFrom: startDate,
            validTo: endDate,
            notes,
            practiceIds: [practiceId],
            participantIds,
          }),
        }),
        "contracts",
      );
      await onCreated(contract);
    } catch (reason) {
      setError((reason as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <Modal title="Новый договор" onClose={onClose}>
      <form
        onSubmit={(event) => {
          event.preventDefault();
          void submit();
        }}
      >
        <div className="staff-form-grid contract-form">
          <label className="staff-field">
            <span>Номер договора</span>
            <div className="contract-number-row">
              <input
                className="input"
                value={number}
                required
                onChange={(event) => setNumber(event.target.value)}
              />
              <button
                type="button"
                className="btn btn-secondary"
                onClick={() => setNumber(contractNumber())}
              >
                Сегодня
              </button>
            </div>
            <small className="text-muted">
              Формат ДДММГГ без первых двух цифр года, например 091226.
            </small>
          </label>
          <label className="staff-field">
            <span>Организация</span>
            <select
              className="input"
              required
              value={organizationId}
              onChange={(event) => {
                setOrganizationId(event.target.value);
                setPracticeId("");
                setParticipantIds([]);
              }}
            >
              <option value="">Выберите организацию</option>
              {(lookups?.organizations ?? []).map((organization) => (
                <option key={organization.id} value={organization.id}>
                  {String(organization.name)}
                  {organization.inn ? ` · ИНН ${organization.inn}` : ""}
                </option>
              ))}
            </select>
          </label>
          <label className="staff-field wide">
            <span>Практика</span>
            <select
              className="input"
              required
              value={practiceId}
              onChange={(event) => {
                setPracticeId(event.target.value);
                setParticipantIds([]);
              }}
            >
              <option value="">Выберите практику</option>
              {(lookups?.practices ?? []).map((practice) => (
                <option key={practice.id} value={practice.id}>
                  {String(practice.professionalModule ?? "")} ·{" "}
                  {String(practice.name)}
                </option>
              ))}
            </select>
          </label>
          <label className="staff-field">
            <span>Начало действия</span>
            <input
              className="input"
              type="date"
              required
              value={startDate}
              onChange={(event) => setStartDate(event.target.value)}
            />
          </label>
          <label className="staff-field">
            <span>Окончание действия</span>
            <input
              className="input"
              type="date"
              required
              value={endDate}
              onChange={(event) => setEndDate(event.target.value)}
            />
          </label>
          <label className="staff-field wide">
            <span>Примечание</span>
            <textarea
              className="input"
              rows={3}
              value={notes}
              onChange={(event) => setNotes(event.target.value)}
            />
          </label>
          <fieldset className="staff-field wide contract-students">
            <legend>
              Студенты договора
              {participantIds.length > 0 && (
                <span className="text-muted">
                  {" "}
                  · выбрано {participantIds.length}
                </span>
              )}
            </legend>
            {!practiceId ? (
              <p className="text-[13px] text-muted">
                Сначала выберите практику.
              </p>
            ) : participants.length ? (
              <div className="contract-participants-list">
                {participants.map((participant) => (
                  <label key={participant.id}>
                    <input
                      type="checkbox"
                      checked={participantIds.includes(String(participant.id))}
                      onChange={(event) =>
                        setParticipantIds((ids) =>
                          event.target.checked
                            ? [...ids, String(participant.id)]
                            : ids.filter(
                                (id) => id !== String(participant.id),
                              ),
                        )
                      }
                    />
                    <span>{String(participant.name ?? "Студент")}</span>
                    <span className="text-[12px] text-muted">
                      {participant.status
                        ? statusLabels[String(participant.status)] ??
                          text(participant.status)
                        : ""}
                    </span>
                  </label>
                ))}
              </div>
            ) : (
              <p className="text-[13px] text-muted">
                В выбранной практике нет студентов.
              </p>
            )}
          </fieldset>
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
            disabled={busy}
            onClick={onClose}
          >
            Отмена
          </button>
          <button
            className="btn btn-primary"
            disabled={busy || lookups === undefined}
          >
            <Check size={16} />
            {busy ? "Сохранение…" : "Создать договор"}
          </button>
        </div>
      </form>
    </Modal>
  );
}
