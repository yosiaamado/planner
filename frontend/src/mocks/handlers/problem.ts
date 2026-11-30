import { HttpResponse } from "msw";

export function problem(status: number, code: string, detail: string, extra: Record<string, unknown> = {}) {
  return HttpResponse.json(
    { type: `/errors/${code.toLowerCase()}`, title: detail, status, detail, code, ...extra },
    { status, headers: { "Content-Type": "application/problem+json" } },
  );
}
