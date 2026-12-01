"use client";

import { RefreshCw } from "lucide-react";
import { lazy, Suspense, useState } from "react";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import { Field, Select } from "@/components/ui/field";
import { SegmentedControl } from "@/components/ui/segmented-control";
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
    <div className="space-y-3 lg:space-y-4" aria-busy="true" aria-label="Memuat summary">
      <div className="grid gap-3 lg:grid-cols-3 lg:gap-4">
        <Skeleton className="h-40 rounded-3xl" />
        <Skeleton className="h-40 rounded-3xl" />
        <Skeleton className="h-40 rounded-3xl" />
      </div>
      <Skeleton className="h-96 rounded-3xl" />
      <Skeleton className="h-96 rounded-3xl" />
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
    <div className="space-y-3 lg:space-y-4">
      <PageHeader
        eyebrow="Arus kas bulanan"
        title="Summary"
        actions={
          <SegmentedControl
            label="Mode perhitungan"
            value={mode}
            onChange={(m) => setMode(m)}
            options={MODES.map((m) => ({ value: m, label: MODE_LABEL[m] }))}
            className="max-w-full"
          />
        }
      />

      <Card as="div" tone="flat" className="grid gap-4 p-4 sm:p-5 lg:grid-cols-[minmax(0,1fr)_24rem] lg:items-end">
        <p className="max-w-xl text-sm text-muted" aria-live="polite">
          {MODE_HINT[mode]}
        </p>
        <div className="grid grid-cols-2 gap-3">
          <RangeSelect label="Dari" value={from} onChange={setFrom} auto="Awal rencana" options={options} />
          <RangeSelect label="Sampai" value={to} onChange={setTo} auto="Akhir proyeksi" options={options} />
        </div>
        {rangeError ? (
          <p role="alert" className="text-sm font-medium text-danger lg:col-span-2">
            {rangeError}
          </p>
        ) : null}
      </Card>

      {rangeError ? null : q.isPending ? (
        <SummarySkeleton />
      ) : q.isError ? (
        <Card as="div" role="alert" className="mx-auto max-w-md space-y-4 text-center">
          <h2 className="text-lg font-semibold">Summary belum bisa dimuat</h2>
          <p className="text-sm text-muted">{describeError(q.error)}</p>
          <Button onClick={() => void q.refetch()} disabled={q.isFetching}>
            <RefreshCw className="size-4" aria-hidden />
            {q.isFetching ? "Memuat…" : "Coba lagi"}
          </Button>
        </Card>
      ) : q.data.rows.length === 0 ? (
        <Card as="div" className="text-center">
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
        </Card>
      ) : (
        <div className={cn("space-y-3 transition-opacity duration-150 lg:space-y-4", q.isFetching && "opacity-60")} aria-busy={q.isFetching}>
          <SummaryStats data={q.data} />
          <Suspense fallback={<Skeleton className="h-96 rounded-3xl" />}>
            <SaldoChart rows={q.data.rows} buffer={q.data.bufferMinimum} mode={MODE_LABEL[q.data.mode].toLowerCase()} />
          </Suspense>
          <Suspense fallback={<Skeleton className="h-96 rounded-3xl" />}>
            <JenisChart rows={q.data.rows} currentMonth={q.data.currentMonth} />
          </Suspense>
          <SummaryTable rows={q.data.rows} currentMonth={q.data.currentMonth} />
          <PlatformBreakdown from={from || undefined} to={to || undefined} currentMonth={q.data.currentMonth} />
        </div>
      )}
    </div>
  );
}
