"use client";

import { useQuery } from "@tanstack/react-query";
import { Download, FileDown, FileText } from "lucide-react";
import { useMemo } from "react";
import {
  EmptyState,
  ErrorState,
  PageHeader,
  SkeletonTable,
} from "@/components/ui";
import { Card } from "@/components/ui";
import { PracticeContextChip } from "@/components/PracticeSelector";
import { api, errorMessage, queryKeys } from "@/lib/api";
import { usePracticeContext } from "@/lib/use-practice-context";

export function TemplatesView() {
  const {
    selectedId,
    practice,
    isPending: practicePending,
  } = usePracticeContext();
  const query = useQuery({
    queryKey: queryKeys.templateList(selectedId ?? undefined),
    queryFn: () => api.templates(selectedId ?? undefined),
  });

  const templates = useMemo(
    () => (query.data ?? []).filter((template) => template.isActive !== false),
    [query.data],
  );

  return (
    <>
      <PageHeader
        title="Шаблоны документов"
        subtitle="Действующие шаблоны DOCX для отчётной документации"
        actions={
          practice ? (
            <PracticeContextChip
              practiceName={practice.practiceName}
              professionalModule={practice.professionalModule}
            />
          ) : undefined
        }
      />
      <Card className="p-0">
        {query.isError ? (
          <div className="p-5">
            <ErrorState
              message={errorMessage(query.error)}
              onRetry={() => void query.refetch()}
            />
          </div>
        ) : query.isPending || practicePending ? (
          <div className="p-5">
            <SkeletonTable rows={6} />
          </div>
        ) : templates.length === 0 ? (
          <EmptyState
            icon={FileDown}
            title="Шаблоны не найдены"
            description="Активные шаблоны появятся здесь после обновления данных."
          />
        ) : (
          <div className="table-wrap rounded-none border-x-0 border-b-0">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Шаблон</th>
                  <th>ПМ</th>
                  <th className="actions">Скачать</th>
                </tr>
              </thead>
              <tbody>
                {templates.map((template) => (
                  <tr key={template.id}>
                    <td>
                      <div className="flex items-center gap-2 font-medium">
                        <FileText
                          size={16}
                          className="shrink-0 text-muted"
                          aria-hidden="true"
                        />
                        <span>{template.name}</span>
                      </div>
                      <div className="mt-0.5 text-[12px] text-muted">
                        {template.code}
                      </div>
                    </td>
                    <td className="whitespace-nowrap text-[13px] text-muted">
                      {template.professionalModule ?? "—"}
                    </td>
                    <td className="actions">
                      {template.downloadUrl && (
                        <a
                          href={template.downloadUrl}
                          download
                          className="btn btn-primary btn-sm"
                        >
                          <Download size={15} aria-hidden="true" /> Скачать
                        </a>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
    </>
  );
}
