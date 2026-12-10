"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { createContext, useContext, useEffect, useState, type ReactNode } from "react";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import {
  ArrowLeftRight,
  Bell,
  BookOpen,
  BriefcaseBusiness,
  Building2,
  ClipboardCheck,
  FileCheck2,
  FileText,
  GraduationCap,
  LayoutDashboard,
  ListChecks,
  LogOut,
  Menu,
  ScrollText,
  Settings,
  ShieldCheck,
  Users,
  X,
  type LucideIcon,
} from "lucide-react";
import { staffRequest, StaffError } from "@/lib/staff/client";
import type { StaffUser } from "@/lib/staff/model";

const Context = createContext<StaffUser | null>(null);
export function useStaffUser() {
  const user = useContext(Context);
  if (!user) throw new Error("Missing staff session");
  return user;
}
const navigation: {
  path: string;
  label: string;
  icon: LucideIcon;
  admin?: boolean;
}[] = [
  { path: "dashboard", label: "Обзор", icon: LayoutDashboard },
  { path: "practices", label: "Практики", icon: BriefcaseBusiness },
  { path: "documents", label: "Документы", icon: FileCheck2 },
  { path: "tasks", label: "Задания", icon: ClipboardCheck },
  {
    path: "curriculum-plans",
    label: "Учебные планы",
    icon: BookOpen,
    admin: true,
  },
  { path: "students", label: "Студенты", icon: GraduationCap, admin: true },
  { path: "groups", label: "Группы", icon: Users, admin: true },
  { path: "teachers", label: "Преподаватели", icon: Users, admin: true },
  { path: "organizations", label: "Организации", icon: Building2 },
  { path: "contracts", label: "Договоры", icon: ScrollText, admin: true },
  { path: "document-templates", label: "Шаблоны", icon: FileText, admin: true },
  { path: "reports", label: "Отчёты", icon: ListChecks },
  { path: "catalogs", label: "Справочники", icon: BookOpen, admin: true },
  {
    path: "audit-logs",
    label: "Журнал действий",
    icon: ShieldCheck,
    admin: true,
  },
  { path: "notifications", label: "Уведомления", icon: Bell },
  {
    path: "settings",
    label: "Настройки колледжа",
    icon: Settings,
    admin: true,
  },
];

export function StaffShell({ children }: { children: ReactNode }) {
  const pathname = usePathname(),
    router = useRouter(),
    queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  useEffect(() => {
    if (pathname === "/staff/login") return;
    try {
      const raw = sessionStorage.getItem("staff:history");
      const stack: string[] = raw ? JSON.parse(raw) : [];
      if (stack[stack.length - 1] !== pathname) {
        stack.push(pathname);
        sessionStorage.setItem(
          "staff:history",
          JSON.stringify(stack.slice(-30)),
        );
      }
    } catch {
      /* session storage can be unavailable */
    }
  }, [pathname]);
  const query = useQuery({
    queryKey: ["staff", "me"],
    queryFn: () => staffRequest<StaffUser>("auth/me"),
    retry: false,
  });
  if (pathname === "/staff/login") return children;
  if (query.isPending)
    return (
      <main className="staff-auth">
        <div className="skeleton h-20 w-72" />
      </main>
    );
  if (query.isError)
    return (
      <main className="staff-auth">
        <div className="staff-login-panel">
          <GraduationCap size={34} className="text-primary" />
          <h1 className="section-title">Кабинет сотрудника</h1>
          <p className="text-muted">
            {query.error instanceof StaffError && query.error.status === 401
              ? "Войдите, чтобы продолжить."
              : query.error.message}
          </p>
          <Link className="btn btn-primary" href="/staff/login">
            Войти
          </Link>
          <Link href="/dashboard" className="text-primary">
            Кабинет студента
          </Link>
        </div>
      </main>
    );
  const user = query.data;
  const current = navigation.find((item) =>
    pathname.startsWith(`/staff/${item.path}`),
  );
  return (
    <Context.Provider value={user}>
      <div className="staff-workspace">
        {open && (
          <button
            className="staff-nav-backdrop"
            aria-label="Закрыть меню"
            onClick={() => setOpen(false)}
          />
        )}
        <aside className={`staff-sidebar ${open ? "is-open" : ""}`}>
          <Link href="/staff/dashboard" className="staff-brand">
            <span className="logo-tile">
              <GraduationCap size={23} />
            </span>
            <span>
              Практика
              <span className="block text-[11px] font-normal text-muted">
                {user.role === "admin"
                  ? "Учебная часть"
                  : "Кабинет преподавателя"}
              </span>
            </span>
          </Link>
          <nav aria-label="Разделы сотрудника">
            {navigation
              .filter((item) => !item.admin || user.role === "admin")
              .map(({ path, label, icon: Icon }) => (
                <Link
                  key={path}
                  href={`/staff/${path}`}
                  onClick={() => setOpen(false)}
                  className={`staff-nav-item ${current?.path === path ? "active" : ""}`}
                  aria-current={current?.path === path ? "page" : undefined}
                >
                  <Icon size={17} />
                  <span>{label}</span>
                </Link>
              ))}
          </nav>
          <div className="staff-sidebar-footer">
            <Link className="staff-nav-item" href="/dashboard">
              <ArrowLeftRight size={17} />
              Кабинет студента
            </Link>
            <button
              className="staff-nav-item"
              onClick={async () => {
                await staffRequest("auth/logout", { method: "POST" });
                queryClient.removeQueries({ queryKey: ["staff"] });
                router.push("/staff/login");
              }}
            >
              <LogOut size={17} />
              Выйти
            </button>
          </div>
        </aside>
        <div className="staff-main">
          <header className="staff-topbar">
            <div className="flex min-w-0 items-center gap-3">
              <button
                className="staff-menu-button icon-btn"
                title="Меню"
                aria-label="Меню"
                onClick={() => setOpen((v) => !v)}
              >
                {open ? <X size={20} /> : <Menu size={20} />}
              </button>
              <span className="font-semibold">
                {current?.label ?? "Кабинет сотрудника"}
              </span>
            </div>
            <Link href="/staff/profile" className="staff-account">
              <span className="hidden text-right sm:block">
                <span className="block text-[12px] font-semibold">
                  {user.displayName}
                </span>
                <span className="block text-[11px] text-muted">
                  {user.role === "admin" ? "Учебная часть" : "Преподаватель"}
                </span>
              </span>
              <span className="avatar">
                {user.displayName
                  .split(" ")
                  .slice(0, 2)
                  .map((p) => p[0])
                  .join("")}
              </span>
            </Link>
          </header>
          <main className="staff-content">{children}</main>
        </div>
      </div>
    </Context.Provider>
  );
}
