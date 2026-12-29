"use client";

import { RefreshCw, Scale } from "lucide-react";
import { lazy, Suspense, useState } from "react";
import { BalanceAdjustSheet } from "@/components/balance/balance-adjust-sheet";
import { BalanceCheckReminder } from "@/components/balance/balance-check-reminder";
import { Button } from "@/components/ui/button";
import { PageHeader } from "@/components/ui/page-header";
import { StatePanel } from "@/components/ui/state-panel";
import { Skeleton } from "@/components/ui/skeleton";
import { TransactionFormSheet, type TransactionFormInitial } from "@/components/transactions/transaction-form-sheet";
import type { BillItem } from "@/lib/api/bills";
import { useDashboard } from "@/lib/api/dashboard";
import { describeError } from "@/lib/api/errors";
import { formatBudgetPeriod } from "@/lib/budget-month";
import { formatDateShort, formatMonth } from "@/lib/month";
import { BillsCard } from "./bills-card";
import { BillsGaugeCard } from "./bills-gauge-card";
import { DashboardSkeleton } from "./dashboard-skeleton";
import { DebtFreeCard } from "./debt-free-card";
import { InsightCard } from "./insight-card";
import { LivingCostCards, LivingWarningBanner } from "./living-cost-section";
import { BalanceCard, ExpenseCard, IncomeCard } from "./kpi-cards";
import { MarkPaidSheet } from "./mark-paid-sheet";
import { SpendingDonutCard } from "./spending-donut-card";
import { StatusRencanaCard } from "./status-rencana-card";

const ProjectionChart = lazy(() => import("./projection-chart"));

export function DashboardView() {
  const q = useDashboard();
  const [markPaid, setMarkPaid] = useState<BillItem | null>(null);
  const [adjusting, setAdjusting] = useState(false);
  const [sheet, setSheet] = useState<{ open: boolean; initial?: TransactionFormInitial }>({ open: false });

  if (q.isPending) return <DashboardSkeleton />;
  if (q.isError || !q.data) {
    return (
      <StatePanel kind="error" title="Dashboard belum bisa dimuat" description={describeError(q.error)} className="mx-auto max-w-md">
        <Button onClick={() => void q.refetch()} disabled={q.isFetching}>
          <RefreshCw className="size-4" aria-hidden />
          {q.isFetching ? "Memuat…" : "Coba lagi"}
        </Button>
      </StatePanel>
    );
  }
  const d = q.data;

  return (
    <div className="space-y-4 lg:space-y-6">
      <PageHeader
        eyebrow={`${formatMonth(d.currentMonth)} (${formatBudgetPeriod(d.currentMonth, d.tanggalBatasGaji)})`}
        title="Ringkasan"
        actions={
          <>
            <p className="text-sm text-muted">Per {formatDateShort(d.today)}</p>
            <Button variant="secondary" onClick={() => setAdjusting(true)}>
              <Scale className="size-4" aria-hidden />
              Sesuaikan saldo
            </Button>
          </>
        }
      />

      <BalanceCheckReminder d={d} onAdjust={() => setAdjusting(true)} />
      <LivingWarningBanner />

      <div className="grid gap-3 lg:grid-cols-12 lg:gap-4">
        <BalanceCard d={d} index={0} />
        <IncomeCard d={d} index={1} />
        <ExpenseCard d={d} index={2} />
        <Suspense fallback={<Skeleton className="h-96 rounded-3xl lg:col-span-8 lg:row-span-2" />}>
          <ProjectionChart d={d} index={3} />
        </Suspense>
        <InsightCard d={d} index={4} />
        <StatusRencanaCard d={d} index={5} />
        <BillsGaugeCard d={d} index={6} />
        <LivingCostCards index={7} />
        <BillsCard d={d} index={9} onPick={(b) => setSheet({ open: true, initial: { platformId: b.platformId, nominal: b.sisa, bulanAnggaran: b.bulan } })} onMarkPaid={setMarkPaid} />
        <SpendingDonutCard d={d} index={10} />
        <DebtFreeCard d={d} index={11} />
      </div>

      <BalanceAdjustSheet open={adjusting} onOpenChange={setAdjusting} />
      <MarkPaidSheet bill={markPaid} onClose={() => setMarkPaid(null)} />
      <TransactionFormSheet
        key={sheet.initial ? `${sheet.initial.platformId}-${sheet.initial.bulanAnggaran}` : "none"}
        open={sheet.open}
        onOpenChange={(open) => setSheet((s) => ({ ...s, open }))}
        initial={sheet.initial}
      />
    </div>
  );
}
