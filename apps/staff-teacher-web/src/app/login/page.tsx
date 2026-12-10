"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { ArrowRight, Eye, EyeOff, GraduationCap, LoaderCircle } from "lucide-react";
import { teacherApi, errorMessage } from "@/lib/api";

export default function LoginPage() {
  const router = useRouter();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setError(null);
    setPending(true);
    try {
      await teacherApi.login(email.trim(), password);
      router.replace("/teacher/dashboard");
    } catch (loginError) {
      setError(errorMessage(loginError));
    } finally {
      setPending(false);
    }
  };

  return (
    <main className="staff-login">
      <div className="staff-login-brand">
        <span className="logo-tile"><GraduationCap size={28} /></span>
        <strong>Производственная практика</strong>
      </div>
      <form className="staff-login-form" onSubmit={handleSubmit}>
        <div className="staff-login-icon"><GraduationCap size={30} /></div>
        <h1>Кабинет преподавателя</h1>
        <p>Вход в систему управления практикой</p>
        <label>
          Электронная почта
          <input
            type="email"
            autoComplete="username"
            required
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            placeholder="name@college.ru"
          />
        </label>
        <label>
          Пароль
          <div className="staff-password">
            <input
              type={showPassword ? "text" : "password"}
              autoComplete="current-password"
              required
              value={password}
              onChange={(event) => setPassword(event.target.value)}
            />
            <button
              type="button"
              title={showPassword ? "Скрыть пароль" : "Показать пароль"}
              aria-label={showPassword ? "Скрыть пароль" : "Показать пароль"}
              onClick={() => setShowPassword((value) => !value)}
            >
              {showPassword ? <EyeOff size={18} /> : <Eye size={18} />}
            </button>
          </div>
        </label>
        {error && <div className="staff-login-error" role="alert">{error}</div>}
        <button className="btn btn-primary" disabled={pending}>
          {pending ? <LoaderCircle size={18} className="animate-spin" /> : <ArrowRight size={18} />}
          {pending ? "Вход…" : "Войти"}
        </button>
      </form>
      <footer>Информационная система управления практикой</footer>
    </main>
  );
}
