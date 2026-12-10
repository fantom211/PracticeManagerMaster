import { NextRequest, NextResponse } from "next/server";

const cookieName = "practice_academic_session";
const resources = new Set(["auth", "dashboard", "specialties", "groups", "students", "teachers", "professional-modules", "practice-types", "document-types", "practice-catalog", "curriculum-plans", "practices", "participants", "organizations", "contracts", "document-templates", "documents", "tasks", "assignment-templates", "assessments", "diary-entries", "reports", "settings", "audit-logs", "notifications"]);
type Context = { params: Promise<{ path: string[] }> };

async function handler(request: NextRequest, context: Context) {
  const { path } = await context.params;
  if (!resources.has(path[0]) || path.some(p => !/^[a-zA-Z0-9-]+$/.test(p))) return NextResponse.json({ detail: "Маршрут не найден" }, { status: 404 });
  if (request.method !== "GET" && request.method !== "HEAD") {
    const origin = request.headers.get("origin");
    const requestOrigin = `${request.headers.get("x-forwarded-proto") ?? "http"}://${request.headers.get("x-forwarded-host") ?? request.headers.get("host") ?? request.nextUrl.host}`;
    if (origin && origin !== requestOrigin && origin !== request.nextUrl.origin) return NextResponse.json({ detail: "Источник запроса не разрешён" }, { status: 403 });
  }
  const base = (process.env.STAFF_BACKEND_URL ?? "http://127.0.0.1:5081").replace(/\/+$/, "");
  const route = path.join("/");
  const login = route === "auth/login" && request.method === "POST";
  if (route === "auth/logout" && request.method === "POST") {
    const response = NextResponse.json({ ok: true });
    response.cookies.set(cookieName, "", { httpOnly: true, path: "/", maxAge: 0, sameSite: "lax" });
    return response;
  }
  const token = request.cookies.get(cookieName)?.value;
  if (!login && !token) return NextResponse.json({ detail: "Войдите в кабинет учебной части" }, { status: 401 });
  try {
    if (!login) {
      const me = await fetch(`${base}/api/v1/auth/me`, { headers: { Authorization: `Bearer ${token}` }, cache: "no-store", signal: AbortSignal.timeout(10000) });
      if (!me.ok) {
        const response = NextResponse.json({ detail: "Сессия истекла. Войдите в кабинет заново" }, { status: 401 });
        response.cookies.set(cookieName, "", { httpOnly: true, path: "/", maxAge: 0, sameSite: "lax" });
        return response;
      }
      const user = await me.json();
      if (user.role !== "admin") return NextResponse.json({ detail: "Кабинет доступен только учебной части" }, { status: 403 });
    }
    const headers = new Headers();
    if (token && !login) headers.set("Authorization", `Bearer ${token}`);
    const contentType = request.headers.get("content-type");
    if (contentType) headers.set("Content-Type", contentType);
    const upstream = await fetch(`${base}/api/v1/${route}${request.nextUrl.search}`, {
      method: request.method, headers, cache: "no-store", redirect: "manual", signal: AbortSignal.timeout(60000),
      body: ["GET", "HEAD"].includes(request.method) ? undefined : await request.arrayBuffer(),
    });
    if (login && upstream.ok) {
      const data = await upstream.json();
      if (data.user?.role !== "admin") return NextResponse.json({ detail: "Эта учётная запись не относится к учебной части" }, { status: 403 });
      const response = NextResponse.json({ user: data.user });
      response.cookies.set(cookieName, data.accessToken, { httpOnly: true, secure: request.nextUrl.protocol === "https:", sameSite: "lax", path: "/", maxAge: 8 * 60 * 60 });
      response.headers.set("Cache-Control", "no-store");
      return response;
    }
    const outgoing = new Headers({ "Cache-Control": "no-store" });
    for (const name of ["content-type", "content-disposition", "x-trace-id", "retry-after"]) {
      const value = upstream.headers.get(name); if (value) outgoing.set(name, value);
    }
    return new Response(upstream.status === 204 ? null : upstream.body, { status: upstream.status, headers: outgoing });
  } catch {
    return NextResponse.json({ detail: "Сервис учебной части недоступен. Повторите запрос позже" }, { status: 502 });
  }
}

export { handler as GET, handler as POST, handler as PATCH, handler as PUT, handler as DELETE };
