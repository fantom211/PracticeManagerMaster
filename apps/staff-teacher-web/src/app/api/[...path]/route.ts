import { cookies } from "next/headers";
import type { NextRequest } from "next/server";

/**
 * Same-origin proxy to the Staff API (PracticeManager.Staff.Api).
 *
 * The Staff API requires a JWT in `Authorization: Bearer`. The token is kept in
 * an httpOnly cookie set after a successful login, so document previews and
 * downloads (plain <a href> / fetch) also work without exposing the token to JS.
 */
const backendUrl = (process.env.BACKEND_URL ?? "http://localhost:5081").replace(/\/+$/, "");
const TOKEN_COOKIE = "teacher_token";

const forwardedResponseHeaders = [
  "content-type",
  "content-disposition",
  "content-length",
  "cache-control",
  "x-trace-id",
];

async function proxy(request: NextRequest, context: { params: Promise<{ path: string[] }> }) {
  const { path } = await context.params;
  const normalized = path.join("/");

  if (normalized === "v1/auth/logout") {
    return new Response(null, {
      status: 204,
      headers: { "set-cookie": `${TOKEN_COOKIE}=; Path=/; HttpOnly; SameSite=Lax; Max-Age=0` },
    });
  }

  if (path[0] !== "v1") {
    return Response.json({ title: "Не найдено", status: 404 }, { status: 404 });
  }

  const target = `${backendUrl}/api/${normalized}${new URL(request.url).search}`;
  const headers = new Headers();
  for (const name of ["accept", "accept-language", "content-type"]) {
    const value = request.headers.get(name);
    if (value) headers.set(name, value);
  }
  const token = (await cookies()).get(TOKEN_COOKIE)?.value;
  if (token) headers.set("authorization", `Bearer ${token}`);

  const init: RequestInit = { method: request.method, headers, redirect: "manual", cache: "no-store" };
  if (request.method !== "GET" && request.method !== "HEAD") {
    init.body = await request.arrayBuffer();
  }

  let upstream: Response;
  try {
    upstream = await fetch(target, init);
  } catch {
    return Response.json(
      { title: "Сервис учебной части недоступен", detail: `Не удалось подключиться к ${backendUrl}.` },
      { status: 502 },
    );
  }

  const body = await upstream.arrayBuffer();
  const responseHeaders = new Headers();
  for (const name of forwardedResponseHeaders) {
    const value = upstream.headers.get(name);
    if (value) responseHeaders.set(name, value);
  }

  const status = upstream.status;
  const bodyless = status === 204 || status === 205 || status === 304;

  if (normalized === "v1/auth/login" && upstream.ok) {
    try {
      const payload = JSON.parse(Buffer.from(body).toString("utf8")) as { accessToken?: string; expiresAt?: string };
      if (payload.accessToken) {
        const maxAge = payload.expiresAt
          ? Math.max(60, Math.floor((Date.parse(payload.expiresAt) - Date.now()) / 1000))
          : 8 * 3600;
        responseHeaders.append(
          "set-cookie",
          `${TOKEN_COOKIE}=${payload.accessToken}; Path=/; HttpOnly; SameSite=Lax; Max-Age=${maxAge}`,
        );
      }
    } catch {
      // The upstream returned an unexpected body — the response is forwarded as-is.
    }
  }
  if (status === 401) {
    responseHeaders.append("set-cookie", `${TOKEN_COOKIE}=; Path=/; HttpOnly; SameSite=Lax; Max-Age=0`);
  }

  return new Response(bodyless ? null : body, { status, headers: responseHeaders });
}

export {
  proxy as DELETE,
  proxy as GET,
  proxy as HEAD,
  proxy as OPTIONS,
  proxy as PATCH,
  proxy as POST,
  proxy as PUT,
};
