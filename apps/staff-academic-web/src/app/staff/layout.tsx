import type { Metadata } from "next";
import { Suspense, type ReactNode } from "react";
import { StaffShell } from "@/components/staff/StaffShell";
import "./staff.css";

export const metadata: Metadata = { title: "Учебная часть — Практика" };

export default function StaffLayout({ children }: { children: ReactNode }) {
  return (
    <Suspense fallback={<div className="staff-session">Загрузка кабинета…</div>}>
      <StaffShell>{children}</StaffShell>
    </Suspense>
  );
}
