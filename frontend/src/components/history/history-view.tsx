"use client";

import { ChevronDown, RefreshCw } from "lucide-react";
import { lazy, Suspense } from "react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import { StatePanel } from "@/components/ui/state-panel";
import { Money } from "@/components/ui/money";
import { Skeleton } from "@/components/ui/skeleton";
import { Stat } from "@/components/ui/stat";
import { describeError } from "@/lib/api/errors";
import { useHistory, type HistoryMonth } from "@/lib/api/history";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { HistoryHeatmap } from "./history-heatmap";

const HistoryChart = lazy(() => import("./history-chart"));

function StatusBadge({ status }: { status: string }) {
  return status === "lunas" ? <Badge tone="success">Lunas</Badge> : <Badge tone="warning">{status.replace(/_/g, " ")}</Badge>;
}

function Stats({ months }: { months: HistoryMonth[] }) {
  const peak = months.reduce((m, x) => (x.totalCicilan > m.totalCicilan ? x : m), months[0]);
  const last = months[months.length - 1];
  const avg = Math.round(months.reduce((s, m) => s + m.totalCicilan, 0) / months.length);
  const vsAvg = avg > 0 ? Math.round(((last.totalCicilan - avg) / avg) * 100) : null;
  return (
    <section aria-label="Ringkasan riwayat" className="grid gap-3 lg:grid-cols-3 lg:gap-4">
      <Card as="div" index={0}>
        <Stat label="Cicilan tertinggi" amount={peak.totalCicilan} format={formatRupiah} caption={formatMonth(peak.bulan)} />
      </Card>
      <Card as="div" index={1}>
        <Stat
          label="Cicilan terakhir"
          amount={last.totalCicilan}
          format={formatRupiah}
          delta={
            vsAvg === null || vsAvg === 0
              ? undefined
              : { label: `${vsAvg > 0 ? "+" : "-"}${Math.abs(vsAvg)}% dari rata-rata`, tone: vsAvg > 0 ? "warning" : "success", trend: vsAvg > 0 ? "up" : "down" }
          }
          caption={formatMonth(last.bulan)}
        />
      </Card>
      <Card as="div" index={2}>
        <Stat label="Rata-rata per bulan" amount={avg} format={formatRupiah} caption={`dari ${months.length} bulan`} />
      </Card>
    </section>
  );
}

function MonthItem({ m }: { m: HistoryMonth }) {
  const items = [...m.items].sort((a, b) => b.nominal - a.nominal);
  return (
    <li>
      <details className="group">
        <summary className="flex min-h-14 cursor-pointer list-none items-center gap-3 px-5 py-3 transition-colors duration-150 hover:bg-surface-2 [&::-webkit-details-marker]:hidden">
          <span className="min-w-0 flex-1">
            <span className="block font-medium">{formatMonth(m.bulan)}</span>
            <span className="block text-sm tabular-nums text-muted">Total cicilan {formatRupiah(m.totalCicilan)}</span>
          </span>
          <StatusBadge status={m.status} />
          <ChevronDown className="size-5 shrink-0 text-muted transition-transform duration-150 group-open:rotate-180" aria-hidden />
        </summary>
        <div className="space-y-4 border-t border-border bg-surface-2/50 px-5 py-4">
          <dl className="grid grid-cols-2 gap-4 text-sm">
            <div>
              <dt className="text-xs text-muted">Pendapatan bersih</dt>
              <dd className="tabular-nums">{m.pendapatanBersih === null ? <span className="text-muted">Tidak tercatat</span> : <Money value={m.pendapatanBersih} />}</dd>
              {m.pendapatanRumus ? <dd className="break-all text-xs text-muted">Rumus: {m.pendapatanRumus}</dd> : null}
            </div>
            <div>
              <dt className="text-xs text-muted">Needs</dt>
              <dd className="tabular-nums">{m.needs === null ? <span className="text-muted">Tidak tercatat</span> : <Money value={m.needs} />}</dd>
            </div>
          </dl>
          {items.length === 0 ? (
            <p className="text-sm text-muted">Tidak ada cicilan tercatat bulan ini.</p>
          ) : (
            <ul className="divide-y divide-border text-sm">
              {items.map((it) => (
                <li key={it.platformId} className="flex items-baseline justify-between gap-3 py-2">
                  <span className="min-w-0 truncate">{it.platformName}</span>
                  <Money value={it.nominal} className="shrink-0 font-medium" />
                </li>
              ))}
            </ul>
          )}
        </div>
      </details>
    </li>
  );
}

export function HistoryView() {
  const q = useHistory();
  const months = q.data?.months ?? [];

  const byYear = new Map<string, HistoryMonth[]>();
  for (const m of [...months].reverse()) {
    const y = m.bulan.slice(0, 4);
    byYear.set(y, [...(byYear.get(y) ?? []), m]);
  }

  return (
    <div className="space-y-3 lg:space-y-4">
      <PageHeader
        eyebrow="Data lama, hanya dibaca"
        title="Riwayat"
        description="Cicilan dari Excel lama. Data ini tidak ikut menghitung saldo berjalan."
      />

      {q.isPending ? (
        <div className="space-y-3 lg:space-y-4" aria-busy="true" aria-label="Memuat riwayat">
          <div className="grid gap-3 lg:grid-cols-3 lg:gap-4">
            <Skeleton className="h-40 rounded-3xl" />
            <Skeleton className="h-40 rounded-3xl" />
            <Skeleton className="h-40 rounded-3xl" />
          </div>
          <Skeleton className="h-80 rounded-3xl" />
          <Skeleton className="h-64 rounded-3xl" />
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Riwayat belum bisa dimuat" description={describeError(q.error)} className="mx-auto max-w-md">
          <Button onClick={() => void q.refetch()} disabled={q.isFetching}>
            <RefreshCw className="size-4" aria-hidden />
            {q.isFetching ? "Memuat…" : "Coba lagi"}
          </Button>
        </StatePanel>
      ) : months.length === 0 ? (
        <StatePanel
          kind="empty"
          title="Belum ada data lama"
          description="Riwayat terisi saat data Excel lama diimpor lewat seed. Setelah itu, bulan-bulan lama muncul di sini."
        />
      ) : (
        <>
          <Stats months={months} />
          <div className="grid gap-3 lg:grid-cols-12 lg:gap-4">
            <Suspense fallback={<Skeleton className="h-80 rounded-3xl lg:col-span-8" />}>
              <HistoryChart months={months} className="lg:col-span-8" />
            </Suspense>
            <HistoryHeatmap months={months} className="lg:col-span-4" />
          </div>
          {[...byYear.entries()].map(([year, list]) => (
            <section key={year} aria-labelledby={`year-${year}`}>
              <h2 id={`year-${year}`} className="px-1 pb-2 text-sm font-semibold text-muted">
                {year}
              </h2>
              <ul className="divide-y divide-border overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
                {list.map((m) => (
                  <MonthItem key={m.bulan} m={m} />
                ))}
              </ul>
            </section>
          ))}
        </>
      )}
    </div>
  );
}
