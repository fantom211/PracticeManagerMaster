"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { ArrowRight, Eye, EyeOff, GraduationCap, LoaderCircle } from "lucide-react";
import { staffRequest } from "@/lib/staff/client";
import { StaffError } from "@/lib/staff/client";

export default function StaffLoginPage() {
  const router = useRouter();
  const cache = useQueryClient();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(() =>
    typeof window !== "undefined" &&
    new URLSearchParams(window.location.search).get("expired")
      ? "Сессия истекла. Войдите в кабинет заново."
      : "",
  );

  async function submit(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      await staffRequest("auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email: email.trim(), password }),
      });
      cache.removeQueries({ queryKey: ["staff"] });
      router.replace("/staff/dashboard");
    } catch (reason) {
      setError(reason instanceof StaffError ? reason.message : "Не удалось войти в кабинет.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <main className="flex min-h-screen items-center justify-center bg-app p-5">
      <div className="w-full max-w-md">
        <div className="mb-6 flex items-center justify-center gap-3">
          <span className="logo-tile"><GraduationCap size={26} /></span>
          <div>
            <div className="text-[17px] font-bold text-ink">Практическая подготовка</div>
            <div className="text-[12px] text-muted">Кабинет сотрудника</div>
          </div>
        </div>
        <form onSubmit={submit} className="card flex flex-col gap-5">
          <div>
            <h1 className="text-[24px] font-bold text-ink">Вход в кабинет</h1>
            <p className="mt-1 text-[13px] text-muted">Используйте учётную запись преподавателя или учебной части.</p>
          </div>
          <label className="label">
            Электронная почта
            <input
              className="input mt-1"
              type="email"
              autoComplete="username"
              required
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              placeholder="name@college.ru"
            />
          </label>
          <label className="label">
            Пароль
            <div className="relative">
              <input
                className="input mt-1 pr-11"
                type={showPassword ? "text" : "password"}
                autoComplete="current-password"
                required
                value={password}
                onChange={(event) => setPassword(event.target.value)}
              />
              <button
                type="button"
                className="absolute right-3 top-1/2 -translate-y-1/2 text-muted"
                title={showPassword ? "Скрыть пароль" : "Показать пароль"}
                aria-label={showPassword ? "Скрыть пароль" : "Показать пароль"}
                onClick={() => setShowPassword((value) => !value)}
              >
                {showPassword ? <EyeOff size={18} /> : <Eye size={18} />}
              </button>
            </div>
          </label>
          {error && <div className="rounded-lg bg-danger-soft px-3 py-2 text-[13px] text-danger" role="alert">{error}</div>}
          <button className="btn btn-primary justify-center" disabled={busy}>
            {busy ? <LoaderCircle size={18} className="animate-spin" /> : <ArrowRight size={18} />}
            {busy ? "Вход…" : "Войти"}
          </button>
        </form>
        <div className="mt-5 text-center">
          <a href="/dashboard" className="text-[13px] font-medium text-primary hover:text-primary-hover">
            Перейти в кабинет студента
          </a>
        </div>
      </div>
    </main>
  );
}
