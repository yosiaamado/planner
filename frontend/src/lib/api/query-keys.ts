import type { QueryClient } from "@tanstack/react-query";
import type { Jenis, Mode, Month } from "./types";

export type TransactionFilters = { bulan?: Month; platformId?: string; jenis?: Jenis; q?: string; page?: number; pageSize?: number };

export const queryKeys = {
  me: ["me"] as const,
  notifications: ["notifications"] as const,
  notificationCount: ["notifications", "count"] as const,
  settings: ["settings"] as const,
  sessions: ["sessions"] as const,
  dashboard: ["dashboard"] as const,
  platforms: (archived: boolean) => ["platforms", archived] as const,
  fixedCosts: ["fixed-costs"] as const,
  plans: (from: Month, to: Month) => ["plans", from, to] as const,
  transactions: (filters: TransactionFilters) => ["transactions", filters] as const,
  bills: (bulan: Month) => ["bills", bulan] as const,
  loans: ["loans"] as const,
  loan: (id: string) => ["loans", id] as const,
  summary: (mode: Mode, from?: Month, to?: Month) => ["summary", mode, from, to] as const,
  summaryPlatforms: (from?: Month, to?: Month) => ["summary-platforms", from, to] as const,
  scenarios: ["scenarios"] as const,
  history: ["history"] as const,
  savings: ["savings"] as const,
  livingCost: (from?: Month, to?: Month) => ["living-cost", from ?? null, to ?? null] as const,
  balanceAdjustments: ["balance-adjustments"] as const,
  joinPlans: ["join-plans"] as const,
  joinPlan: (id: string) => ["join-plans", id] as const,
  joinPlanInvite: (id: string) => ["join-plans", id, "invite"] as const,
  joinPlanEmails: (id: string) => ["join-plans", id, "emails"] as const,
  balanceAdjustmentPreview: (tanggal: string | null) => ["balance-adjustments", "preview", tanggal] as const,
};

export function invalidateMoney(qc: QueryClient) {
  return Promise.all(
    ["dashboard", "bills", "transactions", "plans", "fixed-costs", "summary", "summary-platforms", "loans", "daily", "balance-adjustments", "savings", "living-cost", "join-plans", "notifications"].map((k) => qc.invalidateQueries({ queryKey: [k] })),
  );
}
