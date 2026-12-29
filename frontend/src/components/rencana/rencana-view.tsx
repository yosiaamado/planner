"use client";

import { CalendarPlus, ChevronLeft, ChevronRight, Copy, RefreshCw, Wallet } from "lucide-react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useMemo, useState } from "react";
import { toast } from "sonner";
import { BalanceAdjustSheet } from "@/components/balance/balance-adjust-sheet";
import { PageHeader } from "@/components/ui/page-header";
import { StatePanel } from "@/components/ui/state-panel";
import { Button } from "@/components/ui/button";
import { IconButton } from "@/components/ui/icon-button";
import { MonthRangePicker, type MonthRange } from "@/components/ui/month-range-picker";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { describePlanError, useFillPlan, usePlanGrid } from "@/lib/api/plans";
import { useLivingCost } from "@/lib/api/living-cost";
import { useSettings } from "@/lib/api/settings";
import { defaultBudgetMonth } from "@/lib/budget-month";
import { addMonths, clampMonth, monthBounds, monthOf, monthsBetween, todayJakarta } from "@/lib/month";
import { CellEditorSheet, type CellTarget } from "./cell-editor-sheet";
import { CopyMonthSheet } from "./copy-month-sheet";
import { DailyMonthModal } from "./daily-month-modal";
import { FillSheet } from "./fill-sheet";
import { PlanGrid } from "./plan-grid";
import { SavingsPlanSheet, type SavingsTarget } from "./savings-plan-sheet";

const DEFAULT_SPAN = 12;
const MAX_SPAN = 36;
const MAX_SHIFT = 6;
const MONTH_RE = /^\d{4}-(0[1-9]|1[0-2])$/;
const PRESETS = [6, 12, 24, 36].map((months) => ({ label: `${months} bulan`, months }));

type Bounds = { min: string; max: string };

function parseRange(rawFrom: string | null, rawTo: string | null, current: string, bounds?: Bounds): MonthRange {
  const start = bounds ? clampMonth(current, bounds.min, bounds.max) : current;
  const fallback = { from: start, to: bounds ? clampMonth(addMonths(start, DEFAULT_SPAN - 1), bounds.min, bounds.max) : addMonths(start, DEFAULT_SPAN - 1) };
  if (!rawFrom || !MONTH_RE.test(rawFrom)) return fallback;
  let range: MonthRange;
  // Links from before the range picker only carry `from`.
  if (rawTo === null) range = { from: rawFrom, to: addMonths(rawFrom, DEFAULT_SPAN - 1) };
  else if (!MONTH_RE.test(rawTo) || rawTo < rawFrom || monthsBetween(rawFrom, rawTo) > MAX_SPAN) return fallback;
  else range = { from: rawFrom, to: rawTo };
  if (bounds && (range.from < bounds.min || range.to > bounds.max)) return fallback;
  return range;
}

export function RencanaView() {
  const router = useRouter();
  const params = useSearchParams();
  const settings = useSettings();
  const bounds = settings.data ? monthBounds(settings.data.bulanMulaiRencana) : undefined;
  const rawFrom = params.get("from");
  const rawTo = params.get("to");
  const { from, to } = parseRange(rawFrom, rawTo, monthOf(todayJakarta()), bounds);
  const span = monthsBetween(from, to);
  const step = Math.min(MAX_SHIFT, Math.ceil(span / 2));
  // Wait for the bounds so an out-of-range URL never reaches the API.
  const q = usePlanGrid(from, to, !settings.isPending);
  const living = useLivingCost(from, to, !settings.isPending);
  const warnings = useMemo(() => new Map((living.data?.peringatan ?? []).map((w) => [w.bulan, w])), [living.data]);
  const fillGaji = useFillPlan();
  const [cell, setCell] = useState<CellTarget | null>(null);
  const [daily, setDaily] = useState<CellTarget | null>(null);
  const [savings, setSavings] = useState<SavingsTarget | null>(null);
  const [fillOpen, setFillOpen] = useState(false);
  const [adjusting, setAdjusting] = useState(false);
  const adjustMonth = settings.data ? defaultBudgetMonth(todayJakarta(), "pemasukan", settings.data.tanggalBatasGaji) : null;
  const [copyOpen, setCopyOpen] = useState(false);

  useEffect(() => {
    if (!bounds || rawFrom === null) return;
    if (rawFrom !== from || rawTo !== to) router.replace(`/rencana?from=${from}&to=${to}`, { scroll: false });
  }, [bounds, rawFrom, rawTo, from, to, router]);

  const go = (r: MonthRange) => router.replace(`/rencana?from=${r.from}&to=${r.to}`, { scroll: false });
  const shift = (n: number) => go({ from: addMonths(from, n), to: addMonths(to, n) });

  function onFillGaji() {
    const gaji = q.data?.groups.find((g) => g.jenis === "pemasukan")?.platforms.find((p) => p.isActive);
    const nominal = settings.data?.gajiDefault ?? 0;
    if (!gaji) return void toast.error("Belum ada platform pemasukan aktif.");
    if (nominal <= 0) return void toast.error("Atur gaji default di Pengaturan dulu.");
    fillGaji.mutate(
      { platformId: gaji.platformId, from, to, nominal, onlyEmpty: true },
      {
        onSuccess: (r) => toast.success(`Gaji default mengisi ${r.updated} bulan${r.skipped ? `, ${r.skipped} sudah terisi` : ""}`),
        onError: (e) => toast.error(describePlanError(e)),
      },
    );
  }

  return (
    <div className="space-y-4 lg:space-y-6">
      <PageHeader
        title="Rencana"
        eyebrow={`${span} bulan`}
        description="Pemasukan dan pengeluaran per bulan. Ketuk sel untuk mengubah."
        actions={
          <div className="flex w-full items-center gap-1 sm:w-auto" role="group" aria-label="Rentang bulan">
            <IconButton variant="outline" label="Geser ke bulan sebelumnya" disabled={!!bounds && addMonths(from, -step) < bounds.min} onClick={() => shift(-step)}>
              <ChevronLeft className="size-4" aria-hidden />
            </IconButton>
            <MonthRangePicker
              aria-label="Pilih rentang bulan"
              className="min-w-0 flex-1 tabular-nums sm:w-64 sm:flex-none"
              value={{ from, to }}
              onValueChange={go}
              min={bounds?.min}
              max={bounds?.max}
              maxSpan={MAX_SPAN}
              presets={PRESETS}
            />
            <IconButton variant="outline" label="Geser ke bulan berikutnya" disabled={!!bounds && addMonths(to, step) > bounds.max} onClick={() => shift(step)}>
              <ChevronRight className="size-4" aria-hidden />
            </IconButton>
          </div>
        }
      />

      <div className="flex flex-wrap gap-2 px-1">
        <Button onClick={() => setFillOpen(true)} disabled={!q.data}>
          <CalendarPlus className="size-4" aria-hidden />
          Isi nilai
        </Button>
        <Button variant="secondary" onClick={() => setCopyOpen(true)} disabled={!q.data}>
          <Copy className="size-4" aria-hidden />
          Salin bulan
        </Button>
        <Button variant="ghost" onClick={onFillGaji} disabled={!q.data || fillGaji.isPending}>
          <Wallet className="size-4" aria-hidden />
          {fillGaji.isPending ? "Mengisi…" : "Isi gaji default"}
        </Button>
      </div>

      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat rencana" className="space-y-2">
          <Skeleton className="h-12 rounded-3xl" />
          <Skeleton className="h-96 rounded-3xl" />
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Rencana belum bisa dimuat" description={describeError(q.error)}>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </StatePanel>
      ) : q.data.groups.length === 0 ? (
        <StatePanel kind="empty" title="Belum ada platform untuk direncanakan" description="Tambahkan gaji, tagihan, atau cicilan di halaman Platform, lalu isi rencananya di sini.">
          <Link href="/platform" className="inline-flex min-h-11 items-center rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg">
            Ke Platform
          </Link>
        </StatePanel>
      ) : (
        <PlanGrid data={q.data} warnings={warnings} onEdit={setCell} onOpenDaily={setDaily} onEditSavings={setSavings} adjust={{ month: adjustMonth, onOpen: () => setAdjusting(true) }} />
      )}

      <SavingsPlanSheet target={savings} months={q.data?.months ?? []} onClose={() => setSavings(null)} />
      <BalanceAdjustSheet open={adjusting} onOpenChange={setAdjusting} />
      <CellEditorSheet target={cell} onClose={() => setCell(null)} />
      <DailyMonthModal
        target={daily}
        onClose={() => setDaily(null)}
        onEditPlan={(t) => {
          setDaily(null);
          setCell(t);
        }}
      />
      {q.data ? <FillSheet key={String(fillOpen)} open={fillOpen} onOpenChange={setFillOpen} groups={q.data.groups} months={q.data.months} /> : null}
      {q.data ? <CopyMonthSheet key={`c${copyOpen}`} open={copyOpen} onOpenChange={setCopyOpen} months={q.data.months} /> : null}
    </div>
  );
}
