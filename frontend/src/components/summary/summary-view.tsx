"use client";

import { RefreshCw } from "lucide-react";
import { lazy, Suspense, useState } from "react";
import { Button } from "@/components/ui/button";
import { Field, Select } from "@/components/ui/field";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { useSettings } from "@/lib/api/settings";
import { MODE_HINT, MODE_LABEL, useSummary } from "@/lib/api/summary";
import type { Mode, Month } from "@/lib/api/types";
import { addMonths, formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";
import { PlatformBreakdown } from "./platform-breakdown";
import { SummaryStats } from "./summary-stats";
import { SummaryTable } from "./summary-table";

const SaldoChart = lazy(() => import("./summary-charts").then((m) => ({ default: m.SaldoChart })));
const JenisChart = lazy(() => import("./summary-charts").then((m) => ({ default: m.JenisChart })));

const MODES: Mode[] = ["proyeksi", "rencana", "realisasi"];
const RANGE_MONTHS = 36;

function ModeSwitch({ mode, onChange }: { mode: Mode; onChange: (m: Mode) => void }) {
  return (
    <div role="radiogroup" aria-label="Mode perhitungan" className="inline-flex w-full rounded-xl bg-surface-2 p-1 sm:w-auto">
      {MODES.map((m) => (
        <button
          key={m}
          type="button"
          role="radio"
          aria-checked={mode === m}
          onClick={() => onChange(m)}
          className={cn(
            "min-h-11 flex-1 rounded-lg px-4 text-sm font-semibold transition-colors duration-150 sm:flex-none",
            mode === m ? "bg-surface text-text shadow-sm" : "text-muted hover:text-text",
          )}
        >
          {MODE_LABEL[m]}
        </button>
      ))}
    </div>
  );
}

function RangeSelect({ label, value, onChange, auto, options }: { label: string; value: string; onChange: (v: string) => void; auto: string; options: Month[] }) {
  return (
    <Field label={label}>
      {(p) => (
        <Select {...p} value={value} onChange={(e) => onChange(e.target.value)}>
          <option value="">{auto}</option>
          {options.map((m) => (
            <option key={m} value={m}>
              {formatMonth(m)}
            </option>
          ))}
        </Select>
      )}
    </Field>
  );
}

function SummarySkeleton() {
  return (
    <div className="space-y-4" aria-busy="true" aria-label="Memuat summary">
      <Skeleton className="h-28 rounded-2xl" />
      <Skeleton className="h-80 rounded-2xl" />
      <Skeleton className="h-96 rounded-2xl" />
    </div>
  );
}

export function SummaryView() {
  const [mode, setMode] = useState<Mode>("proyeksi");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const settings = useSettings();
  const rangeError = from && to && from > to ? "Bulan awal tidak boleh setelah bulan akhir." : null;
  const q = useSummary(mode, from || undefined, to || undefined, !rangeError);

  const start = settings.data?.bulanMulaiRencana;
  const options = start ? Array.from({ length: RANGE_MONTHS }, (_, i) => addMonths(start, i)) : [];

  return (
    <div className="space-y-4">
      <header className="space-y-4">
        <div>
          <p className="text-xs font-medium uppercase tracking-wider text-muted">Arus kas bulanan</p>
          <h1 className="text-2xl font-semibold">Summary</h1>
        </div>
        <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
          <div className="space-y-2">
            <ModeSwitch mode={mode} onChange={setMode} />
            <p className="max-w-xl text-sm text-muted" aria-live="polite">
              {MODE_HINT[mode]}
            </p>
          </div>
          <div className="grid grid-cols-2 gap-3 lg:w-96">
            <RangeSelect label="Dari" value={from} onChange={setFrom} auto="Awal rencana" options={options} />
            <RangeSelect label="Sampai" value={to} onChange={setTo} auto="Akhir proyeksi" options={options} />
          </div>
        </div>
        {rangeError ? (
          <p role="alert" className="text-sm font-medium text-danger">
            {rangeError}
          </p>
        ) : null}
      </header>

      {rangeError ? null : q.isPending ? (
        <SummarySkeleton />
      ) : q.isError ? (
        <div role="alert" className="mx-auto max-w-md space-y-4 rounded-2xl border border-border bg-surface p-6 text-center">
          <h2 className="text-lg font-semibold">Summary belum bisa dimuat</h2>
          <p className="text-sm text-muted">{describeError(q.error)}</p>
          <Button onClick={() => void q.refetch()} disabled={q.isFetching}>
            <RefreshCw className="size-4" aria-hidden />
            {q.isFetching ? "Memuat…" : "Coba lagi"}
          </Button>
        </div>
      ) : q.data.rows.length === 0 ? (
        <div className="rounded-2xl border border-border bg-surface p-6 text-center">
          <h2 className="text-lg font-semibold">Tidak ada bulan pada rentang ini</h2>
          <p className="mt-1 text-sm text-muted">Ubah bulan awal atau akhir, atau kembalikan ke Otomatis.</p>
          <Button
            variant="secondary"
            className="mt-4"
            onClick={() => {
              setFrom("");
              setTo("");
            }}
          >
            Setel ulang rentang
          </Button>
        </div>
      ) : (
        <div className={cn("space-y-4 transition-opacity duration-150", q.isFetching && "opacity-60")} aria-busy={q.isFetching}>
          <SummaryStats data={q.data} />
          <Suspense fallback={<Skeleton className="h-96 rounded-2xl" />}>
            <SaldoChart rows={q.data.rows} buffer={q.data.bufferMinimum} mode={MODE_LABEL[q.data.mode].toLowerCase()} />
          </Suspense>
          <SummaryTable rows={q.data.rows} currentMonth={q.data.currentMonth} />
          <Suspense fallback={<Skeleton className="h-96 rounded-2xl" />}>
            <JenisChart rows={q.data.rows} />
          </Suspense>
          <PlatformBreakdown from={from || undefined} to={to || undefined} currentMonth={q.data.currentMonth} />
        </div>
      )}
    </div>
  );
}
