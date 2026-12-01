import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { problemToError } from "./errors";
import { invalidateMoney } from "./query-keys";
import type { DailyEntry, DailyKind, DailyLinks } from "./daily";
import type { DateStr, Month } from "./types";

export type { DailyKind, DailyLinkRef, DailyLinks } from "./daily";

export type PlatformMonthEntry = Omit<DailyEntry, "createdAt" | "updatedAt">;

export type PlatformMonth = {
  platformId: string;
  platformName: string;
  kind: DailyKind;
  bulan: Month;
  rencana: number;
  realisasi: number;
  dailyTotal: number;
  otherTotal: number;
  truncated: boolean;
  days: { tanggal: DateStr; total: number; entries: PlatformMonthEntry[] }[];
  categories: { categoryId: string | null; name: string; icon: string; warna: string; total: number; count: number }[];
};

export type PutLinksBody = { expensePlatformId: string; incomePlatformId: string };
export type PutLinksResult = { links: DailyLinks; movedEntries: { expense: number; income: number } };

export function useDailyPlatformMonth(platformId: string | null, bulan: Month | null, enabled = true) {
  return useQuery({
    enabled: enabled && !!platformId && !!bulan,
    queryKey: ["daily", "platform-month", platformId, bulan],
    queryFn: () => apiFetch<PlatformMonth>(`/api/daily/platform-month?platformId=${encodeURIComponent(platformId ?? "")}&bulan=${bulan}`),
  });
}

export function useDailyLinks() {
  return useQuery({ queryKey: ["daily", "links"], queryFn: () => apiFetch<DailyLinks>("/api/daily/links") });
}

export function usePutDailyLinks() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: PutLinksBody) => apiFetch<PutLinksResult>("/api/daily/links", { method: "PUT", json: body }),
    onSuccess: () =>
      Promise.all([
        qc.invalidateQueries({ queryKey: ["daily"] }),
        qc.invalidateQueries({ queryKey: ["platforms"] }),
        invalidateMoney(qc),
      ]),
  });
}

export type EntryCounts = Record<DailyKind, number>;

export function useDailyEntryCounts(enabled: boolean) {
  return useQuery({
    enabled,
    queryKey: ["daily", "entry-counts"],
    queryFn: async (): Promise<EntryCounts> => {
      const rows = await apiFetch<{ kind: DailyKind; entryCount: number }[]>("/api/daily/categories?includeArchived=true");
      const sum: EntryCounts = { expense: 0, income: 0 };
      for (const r of rows) sum[r.kind] += r.entryCount;
      return sum;
    },
  });
}

export type AiMarkdownParams = { from?: Month; to?: Month; txFrom?: Month; txTo?: Month };

export function aiMarkdownUrl(params: AiMarkdownParams = {}): string {
  const sp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) if (v) sp.set(k, v);
  const s = sp.toString();
  return `/api/export/ai-context.md${s ? `?${s}` : ""}`;
}

export async function fetchAiMarkdown(params: AiMarkdownParams = {}): Promise<string> {
  const res = await fetch(aiMarkdownUrl(params), { credentials: "same-origin", headers: { Accept: "text/markdown" } });
  if (!res.ok) {
    let body: unknown = null;
    try {
      body = await res.json();
    } catch {
      body = null;
    }
    throw problemToError(res.status, body);
  }
  return res.text();
}
