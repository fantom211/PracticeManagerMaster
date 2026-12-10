"use client";

import { useMemo, useState } from "react";
import { Eye, FileText, Search } from "lucide-react";
import Link from "next/link";
import { useQuery } from "@tanstack/react-query";
import { teacherApi, teacherQueryKeys, errorMessage } from "@/lib/api";
import { formatDateTime } from "@/lib/format";
import { documentFilters, documentTone } from "@/lib/statuses";
import { Card, EmptyState, ErrorState, PageHeader, SkeletonTable, StatusPill } from "@/components/ui";

export function TeacherDocumentsView() {
  const [filter, setFilter] = useState("all");
  const [search, setSearch] = useState("");
  const [type, setType] = useState("");

  const query = useQuery({ queryKey: teacherQueryKeys.documents, queryFn: () => teacherApi.documents() });

  const types = useMemo(
    () => [...new Set((query.data ?? []).map((document) => document.typeName))].sort((a, b) => a.localeCompare(b, "ru")),
    [query.data],
  );

  const documents = useMemo(() => {
    const term = search.trim().toLocaleLowerCase("ru-RU");
    return (query.data ?? []).filter((document) => {
      const matchesFilter = filter === "all" || document.status === filter;
      const matchesType = !type || document.typeName === type;
      const matchesSearch =
        !term ||
        document.studentName.toLocaleLowerCase("ru-RU").includes(term) ||
        document.practiceName.toLocaleLowerCase("ru-RU").includes(term) ||
        document.typeName.toLocaleLowerCase("ru-RU").includes(term);
      return matchesFilter && matchesType && matchesSearch;
    });
  }, [query.data, filter, search, type]);

  if (query.isError) {
    return <ErrorState message={errorMessage(query.error)} onRetry={() => void query.refetch()} />;
  }

  if (query.isPending) {
    return (
      <div className="flex flex-col gap-5">
        <div className="skeleton h-9 w-64" />
        <SkeletonTable rows={4} />
      </div>
    );
  }

  return (
    <>
      <PageHeader
        title="Документы"
        subtitle="Документы студентов на проверке: статусы, версии, комментарии, приём и возврат"
      />

      <Card className="p-0">
        <div className="flex flex-col gap-4 p-5">
          <div className="inline-flex w-fit flex-wrap gap-1 rounded-xl bg-neutral-soft p-1" role="group" aria-label="Раздел документов">
            <button
              type="button"
              onClick={() => setFilter("all")}
              className="rounded-lg bg-white px-3.5 py-1.5 text-[13px] font-semibold text-primary shadow-sm"
              aria-pressed={filter === "all"}
            >
              Все
            </button>
            {documentFilters
              .filter((item) => item.key !== "all")
              .map((item) => (
                <button
                  key={item.key}
                  type="button"
                  onClick={() => setFilter(item.key)}
                  className={`rounded-lg px-3.5 py-1.5 text-[13px] font-medium transition-colors ${
                    filter === item.key
                      ? "bg-primary text-white"
                      : "bg-white text-muted hover:bg-line hover:text-ink"
                  }`}
                  aria-pressed={filter === item.key}
                >
                  {item.label}
                </button>
              ))}
          </div>

          <div className="relative w-full sm:max-w-sm">
            <Search size={16} className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-muted" aria-hidden="true" />
            <input
              className="input pl-9"
              type="search"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="Поиск по студенту, практике, документу"
              aria-label="Поиск по студенту, практике, документу"
            />
          </div>
          <select
            className="input w-full sm:max-w-[240px]"
            aria-label="Вид документа"
            value={type}
            onChange={(event) => setType(event.target.value)}
          >
            <option value="">Все виды документов</option>
            {types.map((item) => (
              <option key={item} value={item}>
                {item}
              </option>
            ))}
          </select>
        </div>

        {documents.length === 0 ? (
          <EmptyState
            icon={FileText}
            title="Документы не найдены"
            description="Измените фильтр или поисковый запрос."
          />
        ) : (
          <div className="table-wrap rounded-none border-x-0 border-b-0">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Документ</th>
                  <th>Студент</th>
                  <th>Статус</th>
                  <th>Версия</th>
                  <th>Обновлён</th>
                  <th className="actions">Действие</th>
                </tr>
              </thead>
              <tbody>
                {documents.map((document) => (
                  <tr key={document.documentId}>
                    <td>
                      <Link
                        href={`/teacher/documents/${document.documentId}`}
                        className="flex items-center gap-2 font-medium hover:text-primary"
                      >
                        <FileText size={16} className="shrink-0 text-muted" aria-hidden="true" />
                        {document.typeName}
                      </Link>
                      <div className="mt-0.5 text-[12px] text-muted">
                        {document.moduleCode} · {document.practiceName}
                      </div>
                    </td>
                    <td>
                      <Link href={`/teacher/practices`} className="font-medium hover:text-primary">
                        {document.studentName}
                      </Link>
                      <div className="mt-0.5 text-[12px] text-muted">{document.stageName ?? "—"}</div>
                    </td>
                    <td>
                      <StatusPill label={document.statusLabel} tone={documentTone(document.status)} />
                    </td>
                    <td className="text-[13px] text-muted">{document.currentVersionNumber ? `v${document.currentVersionNumber}` : "—"}</td>
                    <td className="whitespace-nowrap text-[13px] text-muted">{formatDateTime(document.updatedAt)}</td>
                    <td className="actions">
                      <div className="flex items-center justify-end gap-1">
                        <Link href={`/teacher/documents/${document.documentId}`} className="btn btn-ghost btn-sm">
                          <Eye size={15} /> Проверить
                        </Link>
                      </div>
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
