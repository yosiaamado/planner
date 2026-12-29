import { keepPreviousData, useMutation, useQuery, useQueryClient, type QueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { DateStr, Jenis, Month } from "./types";

export type DailyKind = "expense" | "income";
export type DailyIcon =
  | "utensils" | "bus" | "shopping-bag" | "gamepad-2" | "heart-pulse" | "circle-ellipsis" | "wallet"
  | "banknote" | "coffee" | "home" | "gift" | "fuel" | "shirt" | "baby" | "graduation-cap" | "plane"
  | "phone" | "zap" | "dog" | "sparkles";
export type CategoryBudgetStatus = "aman" | "hampir" | "over" | "tanpa_budget";

export type DailyCategory = {
  id: string;
  kind: DailyKind;
  name: string;
  icon: DailyIcon;
  warna: string;
  sortOrder: number;
  isArchived: boolean;
  entryCount: number;
};

export type DailyEntry = {
  id: string;
  kind: DailyKind;
  tanggal: DateStr;
  bulan: Month;
  nominal: number;
  catatan: string | null;
  categoryId: string;
  categoryName: string;
  categoryIcon: DailyIcon;
  categoryWarna: string;
  platformId: string;
  createdAt: string;
  updatedAt: string;
};

export type DailyLinkRef = { platformId: string; name: string; jenis: Jenis; persisted: boolean };
export type DailyLinks = { expense: DailyLinkRef | null; income: DailyLinkRef | null };

export type DailyDay = { tanggal: DateStr; expense: number; income: number; entries: DailyEntry[] };
export type DailyEntriesResponse = { bulan: Month; days: DailyDay[]; truncated: boolean };

export type DailyCategorySpend = {
  categoryId: string | null;
  name: string;
  icon: DailyIcon;
  warna: string;
  spent: number;
  budget: number | null;
  sisa: number | null;
  status: CategoryBudgetStatus;
};

export type DailyOverview = {
  bulan: Month;
  today: DateStr;
  daysInMonth: number;
  remainingDays: number;
  links: DailyLinks;
  budget: number;
  spent: number;
  spentToday: number;
  sisaBulanIni: number;
  sisaPerHari: number | null;
  jatahHariIni: number | null;
  sisaHariIni: number | null;
  overBudget: boolean;
  income: { rencana: number; realisasi: number };
  perDay: { tanggal: DateStr; expense: number; income: number }[];
  perCategory: DailyCategorySpend[];
  categoryBudgetTotal: number;
};

export type DailyEntryInput = { tanggal: DateStr; nominal: number; categoryId: string; catatan: string | null };
export type DailyBudgetItem = { categoryId: string; nominal: number };
export type DailyBudgets = { bulan: Month; items: DailyBudgetItem[] };
export type DailyCategoryInput = { name: string; icon: DailyIcon; warna: string };

export const dailyKeys = {
  all: ["daily"] as const,
  overview: (bulan: Month) => ["daily", "overview", bulan] as const,
  entries: (bulan: Month, kind?: DailyKind, categoryId?: string) => ["daily", "entries", bulan, kind ?? null, categoryId ?? null] as const,
  categories: (kind?: DailyKind, includeArchived = false) => ["daily", "categories", kind ?? null, includeArchived] as const,
  budgets: (bulan: Month) => ["daily", "budgets", bulan] as const,
};

const INVALIDATED = ["daily", "transactions", "plans", "summary", "summary-platforms", "dashboard", "bills", "loans"];

function invalidateDaily(qc: QueryClient) {
  return Promise.all(INVALIDATED.map((k) => qc.invalidateQueries({ queryKey: [k] })));
}

export function useDailyOverview(bulan: Month, enabled = true) {
  return useQuery({ enabled, queryKey: dailyKeys.overview(bulan), queryFn: () => apiFetch<DailyOverview>(`/api/daily/overview?bulan=${bulan}`) });
}

export function useDailyEntries(bulan: Month, filters: { kind?: DailyKind; categoryId?: string } = {}, enabled = true) {
  const params = new URLSearchParams({ bulan });
  if (filters.kind) params.set("kind", filters.kind);
  if (filters.categoryId) params.set("categoryId", filters.categoryId);
  return useQuery({
    enabled,
    queryKey: dailyKeys.entries(bulan, filters.kind, filters.categoryId),
    queryFn: () => apiFetch<DailyEntriesResponse>(`/api/daily/entries?${params}`),
  });
}

export function useDailyCategories(kind?: DailyKind, includeArchived = false) {
  const params = new URLSearchParams();
  if (kind) params.set("kind", kind);
  if (includeArchived) params.set("includeArchived", "true");
  return useQuery({
    queryKey: dailyKeys.categories(kind, includeArchived),
    queryFn: () => apiFetch<DailyCategory[]>(`/api/daily/categories?${params}`),
    staleTime: 5 * 60_000,
    placeholderData: keepPreviousData,
  });
}

export function useCreateDailyEntry() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: DailyEntryInput) => apiFetch<DailyEntry>("/api/daily/entries", { method: "POST", json: body }),
    onSuccess: () => invalidateDaily(qc),
  });
}

/** Not a hook mutation: an undo toast outlives the component that raised it, and mutate() callbacks die with it. */
export async function restoreDailyEntry(qc: QueryClient, body: DailyEntryInput): Promise<void> {
  await apiFetch<DailyEntry>("/api/daily/entries", { method: "POST", json: body });
  await invalidateDaily(qc);
}

export function useUpdateDailyEntry() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ id, ...body }: DailyEntryInput & { id: string }) => apiFetch<DailyEntry>(`/api/daily/entries/${id}`, { method: "PUT", json: body }),
    onSuccess: () => invalidateDaily(qc),
  });
}

export function useDeleteDailyEntry() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/daily/entries/${id}`, { method: "DELETE" }),
    onSuccess: () => invalidateDaily(qc),
  });
}

export function useDailyBudgets(bulan: Month) {
  return useQuery({ queryKey: dailyKeys.budgets(bulan), queryFn: () => apiFetch<DailyBudgets>(`/api/daily/budgets?bulan=${bulan}`) });
}

export function usePutDailyBudgets() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: DailyBudgets) => apiFetch<DailyBudgets>("/api/daily/budgets", { method: "PUT", json: body }),
    onSuccess: () => invalidateDaily(qc),
  });
}

export function useCopyDailyBudgets() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: { sourceMonth: Month; targetMonth: Month; overwrite: boolean }) =>
      apiFetch<{ copied: number; skipped: number }>("/api/daily/budgets/copy", { method: "POST", json: body }),
    onSuccess: () => invalidateDaily(qc),
  });
}

export function useCreateDailyCategory() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: DailyCategoryInput & { kind: DailyKind }) => apiFetch<DailyCategory>("/api/daily/categories", { method: "POST", json: body }),
    onSuccess: () => invalidateDaily(qc),
  });
}

export function useUpdateDailyCategory() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ id, ...body }: DailyCategoryInput & { id: string }) => apiFetch<DailyCategory>(`/api/daily/categories/${id}`, { method: "PUT", json: body }),
    onSuccess: () => invalidateDaily(qc),
  });
}

export function useArchiveDailyCategory() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ id, archive }: { id: string; archive: boolean }) =>
      apiFetch<DailyCategory>(`/api/daily/categories/${id}/${archive ? "archive" : "unarchive"}`, { method: "POST" }),
    onSuccess: () => invalidateDaily(qc),
  });
}

export function useReorderDailyCategories() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: { kind: DailyKind; ids: string[] }) => apiFetch<void>("/api/daily/categories/order", { method: "PUT", json: body }),
    onSuccess: () => invalidateDaily(qc),
  });
}
