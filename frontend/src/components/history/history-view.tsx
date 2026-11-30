"use client";

import { ChevronDown, RefreshCw } from "lucide-react";
import { lazy, Suspense } from "react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Money } from "@/components/ui/money";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { useHistory, type HistoryMonth } from "@/lib/api/history";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

const HistoryChart = lazy(() => import("./history-chart"));

function StatusBadge({ status }: { status: string }) {
  return status === "lunas" ? <Badge tone="success">Lunas</Badge> : <Badge tone="warning">{status.replace(/_/g, " ")}</Badge>;
}

function Stats({ months }: { months: HistoryMonth[] }) {
  const peak = months.reduce((m, x) => (x.totalCicilan > m.totalCicilan ? x : m), months[0]);
  const last = months[months.length - 1];
  const avg = Math.round(months.reduce((s, m) => s + m.totalCicilan, 0) / months.length);
  return (
    <section aria-label="Ringkasan riwayat" className="rounded-2xl border border-border bg-surface p-5">
      <dl className="grid gap-5 sm:grid-cols-3 sm:gap-6">
        <div>
          <dt className="text-xs font-medium uppercase tracking-wider text-muted">Cicilan tertinggi</dt>
          <dd className="mt-1 text-2xl font-semibold tabular-nums">{formatRupiah(peak.totalCicilan)}</dd>
          <dd className="text-sm text-muted">{formatMonth(peak.bulan)}</dd>
        </div>
        <div>
          <dt className="text-xs font-medium uppercase tracking-wider text-muted">Cicilan terakhir</dt>
          <dd className="mt-1 text-2xl font-semibold tabular-nums">{formatRupiah(last.totalCicilan)}</dd>
          <dd className="text-sm text-muted">{formatMonth(last.bulan)}</dd>
        </div>
        <div>
          <dt className="text-xs font-medium uppercase tracking-wider text-muted">Rata-rata per bulan</dt>
          <dd className="mt-1 text-2xl font-semibold tabular-nums">{formatRupiah(avg)}</dd>
          <dd className="text-sm text-muted">dari {months.length} bulan</dd>
        </div>
      </dl>
    </section>
  );
}

function MonthItem({ m }: { m: HistoryMonth }) {
  const items = [...m.items].sort((a, b) => b.nominal - a.nominal);
  return (
    <li>
      <details className="group">
        <summary className="flex min-h-14 cursor-pointer list-none items-center gap-3 px-4 py-3 hover:bg-surface-2 [&::-webkit-details-marker]:hidden">
          <span className="min-w-0 flex-1">
            <span className="block font-medium">{formatMonth(m.bulan)}</span>
            <span className="block text-sm tabular-nums text-muted">Total cicilan {formatRupiah(m.totalCicilan)}</span>
          </span>
          <StatusBadge status={m.status} />
          <ChevronDown className="size-5 shrink-0 text-muted transition-transform duration-150 group-open:rotate-180" aria-hidden />
        </summary>
        <div className="space-y-4 border-t border-border bg-surface-2/50 px-4 py-4">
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
    <div className="space-y-4">
      <header>
        <p className="text-xs font-medium uppercase tracking-wider text-muted">Data lama, hanya dibaca</p>
        <h1 className="text-2xl font-semibold">Riwayat</h1>
        <p className="mt-1 max-w-xl text-sm text-muted">Cicilan dari Excel lama. Data ini tidak ikut menghitung saldo berjalan.</p>
      </header>

      {q.isPending ? (
        <div className="space-y-4" aria-busy="true" aria-label="Memuat riwayat">
          <Skeleton className="h-28 rounded-2xl" />
          <Skeleton className="h-80 rounded-2xl" />
          <Skeleton className="h-64 rounded-2xl" />
        </div>
      ) : q.isError ? (
        <div role="alert" className="mx-auto max-w-md space-y-4 rounded-2xl border border-border bg-surface p-6 text-center">
          <h2 className="text-lg font-semibold">Riwayat belum bisa dimuat</h2>
          <p className="text-sm text-muted">{describeError(q.error)}</p>
          <Button onClick={() => void q.refetch()} disabled={q.isFetching}>
            <RefreshCw className="size-4" aria-hidden />
            {q.isFetching ? "Memuat…" : "Coba lagi"}
          </Button>
        </div>
      ) : months.length === 0 ? (
        <div className="rounded-2xl border border-border bg-surface p-6 text-center">
          <h2 className="text-lg font-semibold">Belum ada data lama</h2>
          <p className="mt-1 text-sm text-muted">Riwayat terisi saat data Excel lama diimpor lewat seed. Setelah itu, bulan-bulan lama muncul di sini.</p>
        </div>
      ) : (
        <>
          <Stats months={months} />
          <Suspense fallback={<Skeleton className="h-80 rounded-2xl" />}>
            <HistoryChart months={months} />
          </Suspense>
          {[...byYear.entries()].map(([year, list]) => (
            <section key={year} aria-labelledby={`year-${year}`}>
              <h2 id={`year-${year}`} className="px-1 pb-2 text-sm font-semibold text-muted">
                {year}
              </h2>
              <ul className="divide-y divide-border overflow-hidden rounded-2xl border border-border bg-surface">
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
