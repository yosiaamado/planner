import type { BillItem } from "@/lib/api/bills";
import type { BalanceAdjustment } from "@/lib/api/balance-adjustments";
import type { SavingsEntry } from "@/lib/api/savings";
import type { Transaction } from "@/lib/api/transactions";
import { makeDashboard, platforms, sessions, settings } from "../fixtures";
import { makeStoredLoans } from "../fixtures-loans";
import { makePlanCells, makeTransactions } from "../fixtures-plans";

export type MockSavingsEntry = Omit<SavingsEntry, "saldoSetelah" | "dariRencana">;
export type MockPlanCheck = { platformId: string | null; bulan: string; autoId: string | null; autoNominal: number | null };

function fresh() {
  return {
    dashboard: makeDashboard(),
    transactions: makeTransactions() as Transaction[],
    platforms: structuredClone(platforms),
    settings: { ...settings },
    sessions: structuredClone(sessions),
    planCells: makePlanCells(),
    loans: makeStoredLoans(),
    paidBills: [] as BillItem[],
    balanceAdjustments: [] as BalanceAdjustment[],
    planChecks: [] as MockPlanCheck[],
    savingsPlans: [] as { bulan: string; nominal: number }[],
    savingsEntries: [] as MockSavingsEntry[],
  };
}

export const state = fresh();

export function resetMockState() {
  Object.assign(state, fresh());
}
