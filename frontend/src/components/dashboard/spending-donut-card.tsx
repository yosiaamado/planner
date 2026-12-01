"use client";

import { RefreshCw } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card, CardAction, CardHeader } from "@/components/ui/card";
import { Donut, SERIES, SERIES_OTHER } from "@/components/ui/chart-kit";
import { Skeleton } from "@/components/ui/skeleton";
import { useBills } from "@/lib/api/bills";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth } from "@/lib/month";

const TOP = 5;

export function SpendingDonutCard({ d, index }: { d: Dashboard; index: number }) {
  const q = useBills(d.currentMonth);
  const outflow = (q.data?.items ?? []).filter((b) => !b.jenis.startsWith("pemasukan") && b.rencana > 0).sort((a, b) => b.rencana - a.rencana);
  const total = outflow.reduce((s, b) => s + b.rencana, 0);
  const top = outflow.slice(0, TOP).map((b, i) => ({ key: b.platformId, label: b.platformName, value: b.rencana, color: SERIES[i] }));
  const rest = outflow.slice(TOP).reduce((s, b) => s + b.rencana, 0);
  const rows = rest > 0 ? [...top, { key: "lainnya", label: "Lainnya", value: rest, color: SERIES_OTHER }] : top;

  return (
    <Card index={index} aria-labelledby="donut-title" className="flex flex-col lg:col-span-5">
      <CardHeader title="Komposisi keluar" titleId="donut-title" eyebrow={formatMonth(d.currentMonth)} action={<CardAction href="/rencana" label="Buka rencana bulanan" />} />
      {q.isPending ? (
        <div aria-busy="true" className="flex items-center gap-6">
          <Skeleton className="size-40 shrink-0 rounded-full" />
          <div className="flex-1 space-y-3">
            <Skeleton className="h-4" />
            <Skeleton className="h-4" />
            <Skeleton className="h-4" />
          </div>
        </div>
      ) : q.isError ? (
        <div role="alert" className="space-y-3 text-sm">
          <p className="text-muted">Komposisi pengeluaran belum bisa dimuat.</p>
          <Button variant="secondary" onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </div>
      ) : total === 0 ? (
        <p className="text-sm text-muted">Belum ada pengeluaran terjadwal bulan ini. Isi rencananya di tab Rencana.</p>
      ) : (
        <div className="flex flex-1 flex-col items-center gap-6 sm:flex-row">
          <Donut data={rows} size={160} thickness={20}>
            <span className="text-xl font-light tabular-nums">{formatRupiahShort(total)}</span>
            <span className="text-xs text-muted">rencana keluar</span>
          </Donut>
          <ul aria-label="Komposisi pengeluaran bulan ini" className="w-full min-w-0 flex-1 space-y-2.5 text-sm">
            {rows.map((r) => (
              <li key={r.key} className="flex items-center gap-2.5">
                <span aria-hidden className="size-2.5 shrink-0 rounded-full" style={{ background: r.color }} />
                <span className="min-w-0 flex-1 truncate">{r.label}</span>
                <span className="shrink-0 tabular-nums text-muted">{formatRupiah(r.value)}</span>
                <span className="w-10 shrink-0 text-right font-medium tabular-nums">{Math.round((r.value / total) * 100)}%</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </Card>
  );
}
