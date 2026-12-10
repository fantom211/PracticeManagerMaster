"use client";

import { useParams } from "next/navigation";
import { resources } from "@/lib/staff-model";
import { ResourceDetail } from "@/components/staff/ResourceDetail";

export default function DetailPage() {
  const params = useParams<{ resource: string; id: string }>();
  const resource = params?.resource ?? "";
  const id = params?.id ?? "";
  if ((!resources[resource] && resource !== "participants") || !/^[a-f0-9-]{36}$/i.test(id))
    return <div className="staff-empty">Запись не найдена</div>;
  return <ResourceDetail resource={resource} id={id} />;
}
