import type { NextRequest } from "next/server";

const COOKIE = "practice_staff_session";

async function handle(
  request: NextRequest,
  context: { params: Promise<{ path: string[] }> },
) {
  const { path } = await context.params;
  const normalized = path.join("/");
  const token = request.cookies.get(COOKIE)?.value;
  if (!["GET", "HEAD", "OPTIONS"].includes(request.method)) {
    const origin = request.headers.get("origin");
    if (
      origin &&
      origin !== new URL(request.url).origin &&
      origin !==
        `${request.headers.get("x-forwarded-proto") ?? "http"}://${request.headers.get("x-forwarded-host") ?? request.headers.get("host")}`
    )
      return Response.json(
        { detail: "Недопустимый источник запроса." },
        { status: 403 },
      );
  }
  let response: Response;
  if (normalized === "auth/logout")
    response = new Response(null, { status: 204 });
  else {
    const headers = new Headers();
    for (const key of ["content-type", "accept"]) {
      const value = request.headers.get(key);
      if (value) headers.set(key, value);
    }
    if (token) headers.set("authorization", `Bearer ${token}`);
    try {
      response = await fetch(
        `${(process.env.STAFF_BACKEND_URL ?? "http://127.0.0.1:5081").replace(/\/+$/, "")}/api/v1/${path.map(encodeURIComponent).join("/")}${new URL(request.url).search}`,
        {
          method: request.method,
          headers,
          body: ["GET", "HEAD"].includes(request.method)
            ? undefined
            : await request.arrayBuffer(),
          cache: "no-store",
          redirect: "manual",
          signal: AbortSignal.timeout(30000),
        },
      );
    } catch {
      return Response.json(
        { detail: "Staff API недоступен. Попробуйте ещё раз позже." },
        { status: 502 },
      );
    }
  }
  const outgoing = new Headers({ "Cache-Control": "no-store" });
  for (const key of ["content-type", "content-disposition"]) {
    const value = response.headers.get(key);
    if (value) outgoing.set(key, value);
  }
  const cookieSuffix = `; Path=/api/staff; HttpOnly; SameSite=Lax${new URL(request.url).protocol === "https:" ? "; Secure" : ""}`;
  if (normalized === "auth/login" && response.ok) {
    const body = (await response.json()) as {
      accessToken?: string;
      user?: unknown;
    };
    if (!body.accessToken)
      return Response.json(
        { detail: "API не вернул токен авторизации." },
        { status: 502 },
      );
    outgoing.set(
      "set-cookie",
      `${COOKIE}=${encodeURIComponent(body.accessToken)}; Max-Age=28800${cookieSuffix}`,
    );
    return Response.json(body.user ?? { ok: true }, { headers: outgoing });
  }
  if (response.status === 401 && token)
    outgoing.set("set-cookie", `${COOKIE}=; Max-Age=0${cookieSuffix}`);
  if (normalized === "auth/logout")
    outgoing.set("set-cookie", `${COOKIE}=; Max-Age=0${cookieSuffix}`);
  return new Response(
    [204, 205, 304].includes(response.status)
      ? null
      : await response.arrayBuffer(),
    { status: response.status, headers: outgoing },
  );
}
export {
  handle as GET,
  handle as POST,
  handle as PUT,
  handle as PATCH,
  handle as DELETE,
};
