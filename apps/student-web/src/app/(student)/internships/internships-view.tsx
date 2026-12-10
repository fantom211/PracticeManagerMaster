"use client";

import { useQuery } from "@tanstack/react-query";
import { BriefcaseBusiness, CheckCircle2 } from "lucide-react";
import { useRouter, useSearchParams } from "next/navigation";
import { useMemo, useState } from "react";
import { InternshipPanel } from "@/components/InternshipPanel";
import { Card, EmptyState, ErrorState, PageHeader, SkeletonCard, StatusPill } from "@/components/ui";
import { api, errorMessage, queryKeys } from "@/lib/api";
import { formatDate } from "@/lib/format";
import { stageTone } from "@/lib/statuses";
import type { InternshipModuleGroup, InternshipSummary } from "@/lib/types";

type Group = InternshipModuleGroup | {
  moduleId: null;
  code: "other";
  name: "Без модуля";
  order: number;
  completed: boolean;
  stagesTotal: number;
  stagesCompleted: number;
  internships: InternshipSummary[];
};

function kindRank(kind: string) {
  return kind === "УП" ? 0 : 1;
}

export function InternshipsView() {
  const searchParams = useSearchParams();
  const participantParam = searchParams.get("participantId");

  return (
    <InternshipsContent
      key={participantParam ?? "default"}
      initialParticipant={participantParam}
    />
  );
}

function InternshipsContent({ initialParticipant }: { initialParticipant: string | null }) {
  const router = useRouter();
  const query = useQuery({ queryKey: queryKeys.internships, queryFn: api.internships });

  const groups = useMemo<Group[]>(() => {
    if (!query.data) return [];
    const base: Group[] = [...query.data.modules];
    if (query.data.ungrouped.length > 0) {
      base.push({
        moduleId: null,
        code: "other",
        name: "Без модуля",
        order: 9999,
        completed: false,
        stagesTotal: query.data.ungrouped.length,
        stagesCompleted: query.data.ungrouped.filter((i) => i.status === "completed").length,
        internships: query.data.ungrouped,
      });
    }
    return base;
  }, [query.data]);

  const [selectedId, setSelectedId] = useState<string | null>(initialParticipant);
  const [selectedStageId, setSelectedStageId] = useState<string | null>(null);

  const selectedGroup =
    groups.find((group) => group.internships.some((item) => item.participantId === selectedId)) ??
    groups.find((group) => group.internships.some((item) => item.status === "inProgress")) ??
    groups[0];

  const practices = useMemo(() => {
    if (!selectedGroup) return [];
    return [...selectedGroup.internships].sort(
      (a, b) => kindRank(a.practiceKind) - kindRank(b.practiceKind) || a.practiceIndex - b.practiceIndex,
    );
  }, [selectedGroup]);

  const selectedPractice =
    practices.find((item) => item.participantId === selectedId) ??
    practices.find((item) => item.status === "inProgress") ??
    practices[0];
  const detailQuery = useQuery({
    queryKey: queryKeys.internshipDetail(selectedPractice?.participantId ?? "none"),
    queryFn: () => api.internshipDetail(selectedPractice!.participantId),
    enabled: Boolean(selectedPractice),
  });
  const activeStageId =
    selectedStageId ??
    detailQuery.data?.currentStage?.id ??
    detailQuery.data?.stages[0]?.id ??
    null;
  const activeStage = detailQuery.data?.stages.find((stage) => stage.id === activeStageId) ?? null;

  const selectPractice = (participantId: string) => {
    setSelectedId(participantId);
    setSelectedStageId(null);
    router.replace(`/internships?participantId=${participantId}`, { scroll: false });
  };

  const chooseModule = (group: Group) => {
    const next =
      group.internships.find((item) => item.status === "inProgress") ?? group.internships[0];
    if (next) {
      selectPractice(next.participantId);
      return;
    }
    setSelectedId(null);
    setSelectedStageId(null);
    router.replace("/internships", { scroll: false });
  };

  if (query.isError) {
    return <ErrorState message={errorMessage(query.error)} onRetry={() => void query.refetch()} />;
  }
  if (query.isPending) {
    return (
      <div className="flex flex-col gap-5">
        <div className="skeleton h-9 w-64" />
        <div className="skeleton h-10 w-full max-w-xl" />
        <SkeletonCard lines={4} />
        <SkeletonCard lines={5} />
      </div>
    );
  }

  return (
    <>
      <PageHeader
        title="Мои практики"
        subtitle="Выберите этап практики — информация и документы появятся ниже"
      />

      {groups.length === 0 ? (
        <Card>
          <EmptyState
            icon={BriefcaseBusiness}
            title="Практики не найдены"
            description="Когда вам назначат практики, они появятся здесь."
          />
        </Card>
      ) : (
        <>
          <div className="internship-navigation flex w-max max-w-full flex-col gap-2">
            <div className="flex flex-wrap items-center gap-1 rounded-xl border border-line bg-white/70 px-3 py-2" role="tablist" aria-label="Профессиональные модули">
              {groups.map((group) => (
                <button
                  key={group.code}
                  type="button"
                  role="tab"
                  aria-selected={selectedGroup?.code === group.code}
                  onClick={() => chooseModule(group)}
                  className={`inline-flex items-center gap-2 rounded-full px-3.5 py-1.5 text-[13px] font-medium transition-colors ${
                    selectedGroup?.code === group.code
                      ? "bg-primary text-white"
                       : "text-muted hover:bg-neutral-soft hover:text-ink"
                  }`}
                >
                  {group.code === "other" ? group.name : group.code}
                  <span className="opacity-75">{group.internships.length}</span>
                  {group.completed && group.internships.length > 0 && (
                    <CheckCircle2 size={14} aria-label="Модуль завершён" />
                  )}
                </button>
              ))}
            </div>

            {selectedGroup && (
              <div className="flex flex-col gap-2">
                <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-line bg-white/70 px-3 py-2">
                  <div className="flex flex-wrap items-center gap-1" role="tablist" aria-label="Практики модуля">
                    {practices.map((practice) => {
                      const active = selectedPractice?.participantId === practice.participantId;
                      return (
                        <button
                          key={practice.participantId}
                          type="button"
                          role="tab"
                          aria-selected={active}
                          onClick={() => selectPractice(practice.participantId)}
                          className={`inline-flex items-center gap-2 rounded-full px-3.5 py-1.5 text-[13px] font-medium transition-colors ${
                            active
                              ? "bg-primary text-white"
                              : "text-muted hover:bg-neutral-soft hover:text-ink"
                          }`}
                        >
                          <StageDot status={practice.status} />
                          {practice.practiceCode}
                        </button>
                      );
                    })}
                  </div>
                  {selectedGroup.completed && <StatusPill label="Модуль завершён" tone="success" />}
                </div>

                {selectedPractice && detailQuery.data?.stages && detailQuery.data.stages.length > 0 && (
                  <div className="flex flex-col gap-3 rounded-xl border border-line bg-white/70 px-3 py-2">
                    <div className="flex flex-wrap items-center gap-1" role="tablist" aria-label="Этапы выбранной практики">
                      {detailQuery.data.stages.map((stage) => {
                        const active = activeStageId === stage.id;
                        return (
                          <button
                            key={stage.id}
                            type="button"
                            role="tab"
                            aria-selected={active}
                            onClick={() => setSelectedStageId(stage.id)}
                            className={`inline-flex items-center gap-2 rounded-full px-3.5 py-1.5 text-[13px] font-medium transition-colors ${
                              active
                                ? "bg-primary text-white"
                                : "text-muted hover:bg-neutral-soft hover:text-ink"
                            }`}
                          >
                            <StageDot status={stage.status} />
                            {selectedPractice.practiceCode}.{String(stage.order).padStart(2, "0")}
                          </button>
                        );
                      })}
                    </div>
                    {activeStage && (
                      <div className="flex flex-wrap items-center gap-2 text-[12px] text-muted">
                        <StatusPill label={activeStage.statusLabel} tone={stageTone(activeStage.status)} />
                        <span className="font-medium text-ink">{activeStage.name}</span>
                        <span>
                          {formatDate(activeStage.plannedStart)} — {formatDate(activeStage.plannedEnd)}
                        </span>
                        <span>· {activeStage.plannedHours} ч</span>
                        {detailQuery.data.currentStage?.id === activeStage.id && (
                          <span className="font-semibold text-primary">текущий этап</span>
                        )}
                      </div>
                    )}
                  </div>
                )}
              </div>
            )}
          </div>

          {selectedPractice ? (
            <InternshipPanel participantId={selectedPractice.participantId} stageId={activeStageId ?? undefined} />
          ) : (
            <Card>
              <EmptyState icon={BriefcaseBusiness} title="В этом модуле пока нет практик" />
            </Card>
          )}
        </>
      )}
    </>
  );
}

function StageDot({ status }: { status: string }) {
  const color =
    status === "completed"
      ? "bg-success"
      : status === "inProgress"
        ? "bg-info"
        : status === "failed"
          ? "bg-danger"
          : "bg-slate-300";
  return <span className={`h-2 w-2 rounded-full ${color}`} aria-hidden="true" />;
}
