"use client";

import { RefreshCw } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Field } from "@/components/ui/field";
import { MonthPicker } from "@/components/ui/month-picker";
import { Money } from "@/components/ui/money";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { useSummaryPlatforms, type PlatformSummary } from "@/lib/api/summary";
import { JENIS_LABEL, JENIS_ORDER, type Month } from "@/lib/api/types";

const ZERO = { rencana: 0, realisasi: 0, selisih: 0 };

export function PlatformBreakdown({ from, to, currentMonth }: { from?: Month; to?: Month; currentMonth: Month }) {
  const q = useSummaryPlatforms(from, to);
  const [picked, setPicked] = useState<Month | null>(null);

  const months = q.data ? [...new Set(q.data.flatMap((p) => Object.keys(p.months)))].sort() : [];
  const first = months[0];
  const last = months.at(-1);
  const inRange = (m: Month) => first !== undefined && last !== undefined && m >= first && m <= last;
  const month = picked && inRange(picked) ? picked : months.includes(currentMonth) ? currentMonth : (first ?? null);

  return (
    <Card aria-labelledby="platform-title" index={6}>
      <CardHeader
        title="Rincian per platform"
        titleId="platform-title"
        eyebrow="Rencana, realisasi, dan selisihnya (realisasi dikurangi rencana)."
        action={
          months.length > 0 ? (
            <div className="w-40 shrink-0 sm:w-52">
              <Field label="Bulan">
                {(p) => (
                  <MonthPicker {...p} value={month} onValueChange={setPicked} min={first} max={last} />
                )}
              </Field>
            </div>
          ) : null
        }
      />

      <div>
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
          <p className="rounded-2xl bg-surface-2 p-4 text-sm text-muted">Belum ada rencana atau transaksi pada rentang ini.</p>
        ) : (
          <Groups platforms={q.data} month={month} />
        )}
      </div>
    </Card>
  );
}

function Groups({ platforms, month }: { platforms: PlatformSummary[]; month: Month }) {
  const visible = JENIS_ORDER.some((jenis) => platforms.some((p) => p.jenis === jenis && (p.months[month] || p.isActive)));
  if (!visible) return <p className="rounded-2xl bg-surface-2 p-4 text-sm text-muted">Tidak ada rencana atau transaksi di bulan ini.</p>;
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
                    <p className="col-span-3 flex min-w-0 items-center gap-2 font-medium sm:col-span-1">
                      <span className="min-w-0 truncate">{p.name}</span>
                      {!p.isActive ? <span className="shrink-0 text-xs font-normal text-muted">(diarsipkan)</span> : null}
                      {p.dailyLink ? (
                        <Badge tone="accent" className="shrink-0">
                          Daily Budget
                        </Badge>
                      ) : null}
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
