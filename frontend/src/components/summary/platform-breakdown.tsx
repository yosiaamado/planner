"use client";

import { RefreshCw } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Field, Select } from "@/components/ui/field";
import { Money } from "@/components/ui/money";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { useSummaryPlatforms, type PlatformSummary } from "@/lib/api/summary";
import { JENIS_LABEL, JENIS_ORDER, type Month } from "@/lib/api/types";
import { formatMonth } from "@/lib/month";

const ZERO = { rencana: 0, realisasi: 0, selisih: 0 };

export function PlatformBreakdown({ from, to, currentMonth }: { from?: Month; to?: Month; currentMonth: Month }) {
  const q = useSummaryPlatforms(from, to);
  const [picked, setPicked] = useState<Month | null>(null);

  const months = q.data ? [...new Set(q.data.flatMap((p) => Object.keys(p.months)))].sort() : [];
  const month = picked && months.includes(picked) ? picked : months.includes(currentMonth) ? currentMonth : (months[0] ?? null);

  return (
    <section aria-labelledby="platform-title" className="rounded-2xl border border-border bg-surface p-5">
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h2 id="platform-title" className="text-base font-semibold">
            Rincian per platform
          </h2>
          <p className="text-sm text-muted">Rencana, realisasi, dan selisihnya (realisasi dikurangi rencana).</p>
        </div>
        {months.length > 0 ? (
          <div className="w-full sm:w-52">
            <Field label="Bulan">
              {(p) => (
                <Select {...p} value={month ?? ""} onChange={(e) => setPicked(e.target.value)}>
                  {months.map((m) => (
                    <option key={m} value={m}>
                      {formatMonth(m)}
                    </option>
                  ))}
                </Select>
              )}
            </Field>
          </div>
        ) : null}
      </div>

      <div className="mt-4">
        {q.isPending ? (
          <div className="space-y-2" aria-busy="true">
            <Skeleton className="h-10" />
            <Skeleton className="h-10" />
            <Skeleton className="h-10" />
          </div>
        ) : q.isError ? (
          <div role="alert" className="space-y-3 rounded-xl bg-danger-soft p-4 text-danger">
            <p className="text-sm font-medium">Rincian platform belum bisa dimuat. {describeError(q.error)}</p>
            <Button variant="secondary" onClick={() => void q.refetch()} disabled={q.isFetching}>
              <RefreshCw className="size-4" aria-hidden />
              Coba lagi
            </Button>
          </div>
        ) : month === null ? (
          <p className="rounded-xl bg-surface-2 p-4 text-sm text-muted">Belum ada rencana atau transaksi pada rentang ini.</p>
        ) : (
          <Groups platforms={q.data} month={month} />
        )}
      </div>
    </section>
  );
}

function Groups({ platforms, month }: { platforms: PlatformSummary[]; month: Month }) {
  return (
    <div className="space-y-5">
      <div className="hidden grid-cols-[minmax(0,1fr)_repeat(3,9rem)] gap-3 px-3 text-xs font-medium text-muted sm:grid" aria-hidden>
        <span>Platform</span>
        <span className="text-right">Rencana</span>
        <span className="text-right">Realisasi</span>
        <span className="text-right">Selisih</span>
      </div>
      {JENIS_ORDER.map((jenis) => {
        const list = platforms.filter((p) => p.jenis === jenis && (p.months[month] || p.isActive));
        if (list.length === 0) return null;
        return (
          <div key={jenis}>
            <h3 className="px-3 pb-1 text-xs font-semibold uppercase tracking-wider text-muted">{JENIS_LABEL[jenis]}</h3>
            <ul className="divide-y divide-border">
              {list.map((p) => {
                const c = p.months[month] ?? ZERO;
                return (
                  <li key={p.platformId} className="grid grid-cols-3 gap-x-3 gap-y-1 px-3 py-3 sm:grid-cols-[minmax(0,1fr)_repeat(3,9rem)] sm:items-center">
                    <p className="col-span-3 min-w-0 truncate font-medium sm:col-span-1">
                      {p.name}
                      {!p.isActive ? <span className="ml-2 text-xs font-normal text-muted">(diarsipkan)</span> : null}
                    </p>
                    <Cell label="Rencana" value={c.rencana} />
                    <Cell label="Realisasi" value={c.realisasi} />
                    <Cell label="Selisih" value={c.selisih} signed />
                  </li>
                );
              })}
            </ul>
          </div>
        );
      })}
    </div>
  );
}

function Cell({ label, value, signed }: { label: string; value: number; signed?: boolean }) {
  return (
    <p className="min-w-0 text-sm sm:text-right">
      <span className="block text-xs text-muted sm:hidden">{label}</span>
      <Money value={value} signed={signed} />
    </p>
  );
}
