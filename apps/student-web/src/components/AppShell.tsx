"use client";

import { useQuery } from "@tanstack/react-query";
import {
  Bell,
  BriefcaseBusiness,
  ClipboardCheck,
  CircleAlert,
  FileDown,
  GraduationCap,
  LayoutDashboard,
  LogOut,
  User,
  type LucideIcon,
} from "lucide-react";
import Link from "next/link";
import { usePathname, useSearchParams } from "next/navigation";
import type { ReactNode } from "react";
import { api, queryKeys } from "@/lib/api";
import { initials } from "@/lib/format";
import { withParticipant } from "@/lib/navigation";

type NavItem = { href: string; label: string; icon: LucideIcon; when?: "always" | "outstanding" };

const navItems: NavItem[] = [
  { href: "/dashboard", label: "Личный кабинет", icon: LayoutDashboard },
  { href: "/internships", label: "Мои практики", icon: BriefcaseBusiness },
  { href: "/templates", label: "Шаблоны документов", icon: FileDown },
  { href: "/assignments", label: "Задания", icon: ClipboardCheck },
  { href: "/requirements", label: "Невыполненные требования", icon: CircleAlert, when: "outstanding" },
  { href: "/notifications", label: "Уведомления", icon: Bell },
  { href: "/profile", label: "Профиль", icon: User },
];

const pageMeta: Record<string, { title: string; subtitle: string }> = {
  "/dashboard": {
    title: "Личный кабинет",
    subtitle: "Сводка по практикам, срокам и требованиям",
  },
  "/internships": {
    title: "Мои практики",
    subtitle: "Практики по профессиональным модулям и этапам",
  },
  "/requirements": {
    title: "Невыполненные требования",
    subtitle: "Документы и действия, требующие внимания",
  },
  "/assignments": {
    title: "Задания",
    subtitle: "Задания преподавателя и отчёты по практикам",
  },
  "/progress": {
    title: "Академический прогресс",
    subtitle: "Прогресс по практикам, этапам и документам",
  },
  "/practice": {
    title: "Текущая практика",
    subtitle: "Информация о текущем этапе и документах",
  },
  "/documents": {
    title: "Документы",
    subtitle: "Отчётность по практике, статусы и версии файлов",
  },
  "/templates": {
    title: "Шаблоны документов",
    subtitle: "Действующие шаблоны DOCX для скачивания",
  },
  "/tasks": {
    title: "Задания",
    subtitle: "Задания на практику от руководителя",
  },
  "/notifications": {
    title: "Уведомления",
    subtitle: "Новые события по вашей практике",
  },
  "/profile": {
    title: "Профиль",
    subtitle: "Сведения о студенте",
  },
};

function metaFor(pathname: string) {
  if (pageMeta[pathname]) return pageMeta[pathname];
  if (pathname.startsWith("/internships/")) {
    return {
      title: "Мои практики",
      subtitle: "Детали практики, этапы и документы",
    };
  }
  if (pathname.startsWith("/documents/")) {
    return {
      title: "Документ",
      subtitle: "Просмотр, генерация и загрузка версий",
    };
  }
  return { title: "Личный кабинет", subtitle: "Студенческая практика" };
}

const participantPaths = new Set(["/practice", "/templates", "/tasks"]);

export function AppShell({ children }: { children: ReactNode }) {
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const participantId = searchParams.get("participantId");
  const meta = metaFor(pathname);

  const hrefFor = (href: string) =>
    participantPaths.has(href) ? withParticipant(href, participantId) : href;

  const { data: me } = useQuery({
    queryKey: queryKeys.me,
    queryFn: api.me,
    staleTime: Infinity,
  });
  const { data: notifications } = useQuery({
    queryKey: queryKeys.notifications,
    queryFn: api.notifications,
  });
  const { data: outstanding } = useQuery({
    queryKey: queryKeys.outstanding,
    queryFn: api.outstanding,
  });

  const unread = notifications?.filter((item) => !item.isRead).length ?? 0;
  const outstandingCount = outstanding?.items.length ?? 0;
  const visibleNav = navItems.filter(
    (item) => item.when !== "outstanding" || outstandingCount > 0,
  );

  return (
    <div className="shell">
      <aside className="sidebar" aria-label="Основная навигация">
        <div className="sidebar-logo">
          <div className="logo-tile">
            <GraduationCap size={22} aria-hidden="true" />
          </div>
          <div className="logo-text">
            <span>Личный кабинет</span>
            <span>студента</span>
          </div>
        </div>

        <nav className="nav-list">
          {visibleNav.map(({ href, label, icon: Icon }) => {
            const active = pathname === href || pathname.startsWith(`${href}/`);
            return (
              <Link
                key={href}
                href={hrefFor(href)}
                className={`nav-item ${active ? "nav-item-active" : ""}`}
                aria-current={active ? "page" : undefined}
              >
                <Icon size={18} aria-hidden="true" />
                <span>{label}</span>
                {href === "/requirements" && outstandingCount > 0 && (
                  <span className="nav-badge" aria-label={`${outstandingCount} требований`}>
                    {outstandingCount}
                  </span>
                )}
              </Link>
            );
          })}
        </nav>

        <div className="sidebar-footer">
          <Link href="/staff/login" className="nav-item"><GraduationCap size={18} aria-hidden="true"/><span>Кабинет сотрудника</span></Link>
          <button
            type="button"
            className="nav-item w-full"
            disabled
            title="Выход недоступен в демо-режиме"
          >
            <LogOut size={18} aria-hidden="true" />
            <span>Выйти</span>
          </button>
        </div>
      </aside>

      <div className="main-area">
        <header className="topbar">
          <div className="min-w-0">
            <h2 className="truncate text-[17px] font-semibold text-ink">{meta.title}</h2>
            <p className="topbar-subtitle truncate text-[12px] text-muted">{meta.subtitle}</p>
          </div>
          <div className="topbar-actions">
            <Link
              href="/notifications"
              className="icon-btn bell-wrap"
              aria-label={`Уведомления${unread ? `, непрочитанных: ${unread}` : ""}`}
            >
              <Bell size={18} aria-hidden="true" />
              {unread > 0 && <span className="bell-dot">{unread}</span>}
            </Link>
            <Link href="/profile" aria-label="Открыть профиль" className="flex items-center gap-2">
              <span className="avatar">{initials(me?.shortName ?? me?.fullName ?? "Студент")}</span>
            </Link>
          </div>
        </header>
        <main className="content">{children}</main>
      </div>
    </div>
  );
}
