"use client";

import { useParams } from "next/navigation";
import { Suspense } from "react";
import { resources } from "@/lib/staff-model";
import { ResourceList } from "@/components/staff/ResourceList";
import { StaffSpecialPage } from "@/components/staff/StaffSpecialPage";

export default function ResourcePage() {
  const params = useParams<{ resource: string }>();
  const resource = params?.resource ?? "";
  if (["references", "reports", "settings", "profile"].includes(resource))
    return <StaffSpecialPage section={resource} />;
  if (!resources[resource])
    return <div className="staff-empty">Раздел не найден</div>;
  return (
    <Suspense fallback={<div className="staff-empty">Загрузка…</div>}>
      <ResourceList key={resource} resource={resource} />
    </Suspense>
  );
}
