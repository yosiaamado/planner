"use client";

import { RefreshCw } from "lucide-react";
import Link from "next/link";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import { useDailyOverview, type DailyOverview } from "@/lib/api/daily";
import { describeError } from "@/lib/api/errors";
import { formatMonth, formatRupiah } from "@/lib/format";
import { cn } from "@/lib/utils";
import { CategoryDonut, SpendBars } from "./daily-charts";
import { MonthNav, useBulanParam } from "./month-nav";
import { SpendHeatmap } from "./spend-heatmap";

function Figures({ o }: { o: DailyOverview }) {
  const over = o.overBudget;
  const rows = [
    { label: "Terpakai", value: formatRupiah(o.spent), note: o.budget > 0 ? `dari budget ${formatRupiah(o.budget)}` : "belum ada budget bulanan", warn: over },
    { label: "Pemasukan harian", value: formatRupiah(o.income.realisasi), note: "dicatat bulan ini", warn: false },
    { label: o.overBudget ? "Melebihi budget" : "Sisa bulan ini", value: formatRupiah(Math.abs(o.sisaBulanIni)), note: o.sisaPerHari !== null ? `${formatRupiah(o.sisaPerHari)}/hari, ${o.remainingDays} hari lagi` : "bulan sudah selesai", warn: o.overBudget },
  ];
  return (
    <Card index={0} aria-label="Ringkasan bulan">
      <dl className="grid grid-cols-2 gap-4 sm:grid-cols-3">
        {rows.map((r, i) => (
          <div key={r.label} className={i === 0 ? "col-span-2 sm:col-span-1" : undefined}>
            <dt className="text-xs font-medium text-muted">{r.label}</dt>
            <dd className={cn(i === 0 ? "text-2xl" : "text-lg sm:text-2xl", "font-semibold tabular-nums tracking-tight", r.warn && "text-danger")}>{r.value}</dd>
            <dd className="text-xs text-muted">{r.note}</dd>
          </div>
        ))}
      </dl>
    </Card>
  );
}

export function RingkasanView() {
  const { bulan, current, setBulan, ready } = useBulanParam();
  const q = useDailyOverview(bulan, ready);
  const o = q.data;
  const empty = o ? o.spent === 0 && o.income.realisasi === 0 : false;

  return (
    <div className="space-y-4">
      <h1 className="sr-only">Ringkasan Daily Budget</h1>
      <MonthNav bulan={bulan} current={current} onChange={setBulan} />
      {q.isPending ? (
        <div aria-busy aria-label="Memuat ringkasan" className="space-y-3">
          <Skeleton className="h-28 rounded-3xl" />
          <Skeleton className="h-72 rounded-3xl" />
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Ringkasan belum bisa dimuat" description={describeError(q.error)}>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </StatePanel>
      ) : empty || !o ? (
        <StatePanel kind="empty" title={`Belum ada catatan di ${formatMonth(bulan)}`} description="Grafik muncul setelah ada pengeluaran atau pemasukan yang dicatat.">
          <Link href="/daily" className="inline-flex min-h-11 items-center rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg">
            Ke catatan harian
          </Link>
        </StatePanel>
      ) : (
        <div className="grid gap-4 lg:grid-cols-12 lg:items-start">
          <div className="lg:col-span-12">
            <Figures o={o} />
          </div>
          <div className="lg:col-span-7">
            <SpendBars overview={o} />
          </div>
          <div className="space-y-4 lg:col-span-5">
            <CategoryDonut overview={o} />
            <SpendHeatmap overview={o} />
          </div>
        </div>
      )}
    </div>
  );
}
