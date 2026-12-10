import type { PageResult, Row, Value } from "./model";

export class StaffError extends Error {
  constructor(
    public status: number,
    message: string,
  ) {
    super(message);
  }
}
export async function staffRequest<T>(
  path: string,
  init?: RequestInit,
): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`/api/staff/${path}`, {
      ...init,
      headers:
        init?.body && !(init.body instanceof FormData)
          ? { "Content-Type": "application/json", ...init?.headers }
          : init?.headers,
      cache: "no-store",
    });
  } catch {
    throw new StaffError(0, "Не удалось связаться с сервером.");
  }
  if (!response.ok) {
    if (response.status === 401 && !path.startsWith("auth/")) {
      if (typeof window !== "undefined")
        window.location.assign("/staff/login?expired=1");
    }
    const body = (await response.json().catch(() => ({}))) as {
      detail?: string;
      title?: string;
    };
    throw new StaffError(
      response.status,
      body.detail ?? body.title ?? `Ошибка API (${response.status}).`,
    );
  }
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}
export const staffWrite = <T>(
  path: string,
  body: Record<string, Value>,
  method = "POST",
) => staffRequest<T>(path, { method, body: JSON.stringify(body) });
export const staffFileUrl = (path: string) => `/api/staff/${path}`;
export function toPage(data: unknown): PageResult {
  if (Array.isArray(data))
    return {
      items: data as Row[],
      page: 1,
      pageSize: data.length,
      total: data.length,
    };
  return data as PageResult;
}
export function recordFrom(data: Record<string, Value>, resource: string): Row {
  const keys: Record<string, string> = {
    practices: "practice",
    documents: "document",
    organizations: "organization",
    "curriculum-plans": "plan",
    "document-templates": "template",
    participants: "participant",
    contracts: "contract",
  };
  const value = data[keys[resource]];
  return (
    value && typeof value === "object" && !Array.isArray(value) ? value : data
  ) as Row;
}
