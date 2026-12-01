"use client";

import { ChevronRight, Plus, RefreshCw } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { PageHeader } from "@/components/ui/page-header";
import { StatePanel } from "@/components/ui/state-panel";
import { Badge } from "@/components/ui/badge";
import { Card } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { LOAN_STATUS_LABEL, LOAN_TIPE_LABEL, useLoans, type Loan } from "@/lib/api/loans";
import type { LoanStatus } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { LoanFormSheet } from "./loan-form-sheet";

const ORDER: LoanStatus[] = ["aktif", "rencana", "lunas", "batal"];
export const LOAN_TONE: Record<LoanStatus, "success" | "neutral"> = { aktif: "success", lunas: "success", rencana: "neutral", batal: "neutral" };

export function LoanList() {
  const q = useLoans();
  const [creating, setCreating] = useState(false);
  const items = q.data?.items ?? [];
  const counted = items.filter((l) => l.status === "aktif" || l.status === "lunas").length;

  return (
    <div className="space-y-4 lg:space-y-6">
      <PageHeader
        title="Pinjaman"
        eyebrow="Utang dan cicilan"
        description="Pinjaman aktif, rencana, dan biaya sebenarnya."
        actions={
          <Button onClick={() => setCreating(true)}>
            <Plus className="size-4" aria-hidden />
            Tambah pinjaman
          </Button>
        }
      />

      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat pinjaman" className="space-y-3">
          <Skeleton className="h-32 rounded-3xl" />
          <Skeleton className="h-28 rounded-3xl" />
          <Skeleton className="h-28 rounded-3xl" />
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Pinjaman belum bisa dimuat" description={describeError(q.error)}>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </StatePanel>
      ) : items.length === 0 ? (
        <StatePanel kind="empty" title="Belum ada pinjaman" description="Tambahkan pinjaman agar pencairan dan cicilannya otomatis masuk ke Rencana dan proyeksi saldo.">
          <Button onClick={() => setCreating(true)}>
            <Plus className="size-4" aria-hidden />
            Tambah pinjaman
          </Button>
        </StatePanel>
      ) : (
        <>
          <Card tone="insight" index={0} aria-labelledby="biaya-total">
            <h2 id="biaya-total" className="text-sm font-medium text-white/90">
              Biaya utang aktif
            </h2>
            <p className="mt-2 text-4xl font-light leading-none tracking-tight tabular-nums">{formatRupiah(q.data.totals.biayaUtangAktif)}</p>
            <p className="mt-3 max-w-md text-sm text-white/90">Selisih total bayar dan dana cair dari {counted} pinjaman aktif dan lunas.</p>
          </Card>
          {ORDER.map((status, gi) => {
            const group = items.filter((l) => l.status === status);
            if (group.length === 0) return null;
            return (
              <section key={status} aria-labelledby={`s-${status}`}>
                <h2 id={`s-${status}`} className="mb-2 px-1 text-xs font-medium uppercase tracking-wider text-muted">
                  {LOAN_STATUS_LABEL[status]} ({group.length})
                </h2>
                <ul className="grid gap-3 lg:grid-cols-2">
                  {group.map((l, i) => (
                    <LoanCard key={l.id} loan={l} index={gi + i + 1} />
                  ))}
                </ul>
              </section>
            );
          })}
        </>
      )}

      <LoanFormSheet key={String(creating)} open={creating} onOpenChange={setCreating} />
    </div>
  );
}

function LoanCard({ loan, index }: { loan: Loan; index: number }) {
  return (
    <li className="anim-rise" style={{ "--i": index } as React.CSSProperties}>
      <Link href={`/pinjaman/${loan.id}`} className="flex h-full items-center gap-3 rounded-3xl border border-border bg-surface p-5 shadow-card transition-colors hover:bg-surface-2">
        <div className="min-w-0 flex-1 space-y-1">
          <p className="flex flex-wrap items-center gap-2">
            <span className="truncate font-semibold">{loan.nama}</span>
            <Badge tone={LOAN_TONE[loan.status]}>{LOAN_STATUS_LABEL[loan.status]}</Badge>
            <Badge>{LOAN_TIPE_LABEL[loan.tipe]}</Badge>
          </p>
          <p className="text-sm text-muted tabular-nums">
            Cair {formatRupiah(loan.cair)} · {formatMonth(loan.bulanCair)}
          </p>
          <p className="text-sm text-muted tabular-nums">
            {loan.tipe === "institusi" ? `${formatRupiah(loan.cicilan ?? 0)} × ${loan.tenorBulan} bulan` : `Kembali ${formatRupiah(loan.totalKembali ?? 0)}`} · sampai {formatMonth(loan.metrics.bulanTerakhir)}
          </p>
        </div>
        <div className="shrink-0 text-right">
          <p className="text-xs text-muted">Biaya</p>
          <p className="text-lg font-semibold tabular-nums">{formatRupiah(loan.metrics.biayaPinjaman)}</p>
        </div>
        <span aria-hidden className="flex size-9 shrink-0 items-center justify-center rounded-full border border-border-strong text-muted">
          <ChevronRight className="size-4" />
        </span>
      </Link>
    </li>
  );
}
