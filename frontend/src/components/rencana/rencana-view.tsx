"use client";

import { CalendarPlus, ChevronLeft, ChevronRight, Copy, RefreshCw, Wallet } from "lucide-react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { describePlanError, useFillPlan, usePlanGrid } from "@/lib/api/plans";
import { useSettings } from "@/lib/api/settings";
import { addMonths, formatMonthShort, todayJakarta } from "@/lib/month";
import { CellEditorSheet, type CellTarget } from "./cell-editor-sheet";
import { CopyMonthSheet } from "./copy-month-sheet";
import { FillSheet } from "./fill-sheet";
import { PlanGrid } from "./plan-grid";

const SPAN = 12;
const SHIFT = 6;

export function RencanaView() {
  const router = useRouter();
  const params = useSearchParams();
  const raw = params.get("from");
  const from = raw && /^\d{4}-(0[1-9]|1[0-2])$/.test(raw) ? raw : todayJakarta().slice(0, 7);
  const to = addMonths(from, SPAN - 1);
  const q = usePlanGrid(from, to);
  const settings = useSettings();
  const fillGaji = useFillPlan();
  const [cell, setCell] = useState<CellTarget | null>(null);
  const [fillOpen, setFillOpen] = useState(false);
  const [copyOpen, setCopyOpen] = useState(false);

  const go = (m: string) => router.replace(`/rencana?from=${m}`, { scroll: false });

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
    <div className="space-y-4">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">Rencana</h1>
          <p className="text-sm text-muted">Pemasukan dan pengeluaran per bulan. Ketuk sel untuk mengubah.</p>
        </div>
        <div className="flex items-center gap-1" role="group" aria-label="Rentang bulan">
          <Button variant="secondary" aria-label="Geser ke bulan sebelumnya" className="px-3" onClick={() => go(addMonths(from, -SHIFT))}>
            <ChevronLeft className="size-4" aria-hidden />
          </Button>
          <span className="min-w-36 text-center text-sm font-medium tabular-nums">
            {formatMonthShort(from)} – {formatMonthShort(to)}
          </span>
          <Button variant="secondary" aria-label="Geser ke bulan berikutnya" className="px-3" onClick={() => go(addMonths(from, SHIFT))}>
            <ChevronRight className="size-4" aria-hidden />
          </Button>
        </div>
      </header>

      <div className="flex flex-wrap gap-2">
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
          <Skeleton className="h-12 rounded-2xl" />
          <Skeleton className="h-96 rounded-2xl" />
        </div>
      ) : q.isError ? (
        <div role="alert" className="space-y-3 rounded-2xl border border-border bg-surface p-6 text-center">
          <p className="font-semibold">Rencana belum bisa dimuat</p>
          <p className="text-sm text-muted">{describeError(q.error)}</p>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </div>
      ) : q.data.groups.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-border bg-surface p-8 text-center">
          <p className="font-semibold">Belum ada platform untuk direncanakan</p>
          <p className="mx-auto mt-1 max-w-sm text-sm text-muted">Tambahkan gaji, tagihan, atau cicilan di halaman Platform, lalu isi rencananya di sini.</p>
          <Link href="/platform" className="mt-4 inline-flex min-h-11 items-center rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg">
            Ke Platform
          </Link>
        </div>
      ) : (
        <PlanGrid data={q.data} onEdit={setCell} />
      )}

      <CellEditorSheet target={cell} onClose={() => setCell(null)} />
      {q.data ? <FillSheet key={String(fillOpen)} open={fillOpen} onOpenChange={setFillOpen} groups={q.data.groups} months={q.data.months} /> : null}
      {q.data ? <CopyMonthSheet key={`c${copyOpen}`} open={copyOpen} onOpenChange={setCopyOpen} months={q.data.months} /> : null}
    </div>
  );
}
