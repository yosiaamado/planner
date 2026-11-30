"use client";

import { RefreshCw } from "lucide-react";
import { lazy, Suspense, useState } from "react";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { TransactionFormSheet, type TransactionFormInitial } from "@/components/transactions/transaction-form-sheet";
import type { BillItem } from "@/lib/api/bills";
import { useDashboard } from "@/lib/api/dashboard";
import { describeError } from "@/lib/api/errors";
import { formatMonth } from "@/lib/month";
import { BillsCard } from "./bills-card";
import { DashboardSkeleton } from "./dashboard-skeleton";
import { MarkPaidSheet } from "./mark-paid-sheet";
import { BalanceHero, DebtFreeCard, MonthSummaryCard, WarningCard } from "./summary-cards";

const ProjectionChart = lazy(() => import("./projection-chart"));

export function DashboardView() {
  const q = useDashboard();
  const [markPaid, setMarkPaid] = useState<BillItem | null>(null);
  const [sheet, setSheet] = useState<{ open: boolean; initial?: TransactionFormInitial }>({ open: false });

  if (q.isPending) return <DashboardSkeleton />;
  if (q.isError || !q.data) {
    return (
      <div role="alert" className="mx-auto max-w-md space-y-4 rounded-2xl border border-border bg-surface p-6 text-center">
        <h1 className="text-lg font-semibold">Dashboard belum bisa dimuat</h1>
        <p className="text-sm text-muted">{describeError(q.error)}</p>
        <Button onClick={() => void q.refetch()} disabled={q.isFetching}>
          <RefreshCw className="size-4" aria-hidden />
          {q.isFetching ? "Memuat…" : "Coba lagi"}
        </Button>
      </div>
    );
  }
  const d = q.data;

  return (
    <div className="space-y-4">
      <header>
        <p className="text-xs font-medium uppercase tracking-wider text-muted">{formatMonth(d.currentMonth)}</p>
        <h1 className="text-2xl font-semibold">Ringkasan</h1>
      </header>
      <WarningCard peringatan={d.peringatan} />
      <div className="grid gap-4 lg:grid-cols-12">
        <div className="lg:col-span-7">
          <BalanceHero d={d} />
        </div>
        <div className="lg:col-span-5">
          <MonthSummaryCard d={d} />
        </div>
        <div className="lg:col-span-7">
          <BillsCard d={d} onPick={(b) => setSheet({ open: true, initial: { platformId: b.platformId, nominal: b.sisa } })} onMarkPaid={setMarkPaid} />
        </div>
        <div className="lg:col-span-5">
          <DebtFreeCard d={d} />
        </div>
        <div className="lg:col-span-12">
          <Suspense fallback={<Skeleton className="h-96 rounded-2xl" />}>
            <ProjectionChart d={d} />
          </Suspense>
        </div>
      </div>
      <MarkPaidSheet bill={markPaid} onClose={() => setMarkPaid(null)} />
      <TransactionFormSheet
        key={sheet.initial?.platformId ?? "none"}
        open={sheet.open}
        onOpenChange={(open) => setSheet((s) => ({ ...s, open }))}
        initial={sheet.initial}
      />
    </div>
  );
}
