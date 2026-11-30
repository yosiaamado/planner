"use client";

import { ChevronRight, Plus, RefreshCw } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { Badge } from "@/components/ui/badge";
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
    <div className="space-y-6">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">Pinjaman</h1>
          <p className="text-sm text-muted">Pinjaman aktif, rencana, dan biaya sebenarnya.</p>
        </div>
        <Button onClick={() => setCreating(true)}>
          <Plus className="size-4" aria-hidden />
          Tambah pinjaman
        </Button>
      </header>

      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat pinjaman" className="space-y-3">
          <Skeleton className="h-24 rounded-2xl" />
          <Skeleton className="h-28 rounded-2xl" />
          <Skeleton className="h-28 rounded-2xl" />
        </div>
      ) : q.isError ? (
        <div role="alert" className="space-y-3 rounded-2xl border border-border bg-surface p-6 text-center">
          <p className="font-semibold">Pinjaman belum bisa dimuat</p>
          <p className="text-sm text-muted">{describeError(q.error)}</p>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </div>
      ) : items.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-border bg-surface p-8 text-center">
          <p className="font-semibold">Belum ada pinjaman</p>
          <p className="mx-auto mt-1 max-w-sm text-sm text-muted">Tambahkan pinjaman agar pencairan dan cicilannya otomatis masuk ke Rencana dan proyeksi saldo.</p>
          <Button className="mt-4" onClick={() => setCreating(true)}>
            <Plus className="size-4" aria-hidden />
            Tambah pinjaman
          </Button>
        </div>
      ) : (
        <>
          <section aria-labelledby="biaya-total" className="rounded-2xl border border-border bg-surface p-5">
            <h2 id="biaya-total" className="text-xs font-medium uppercase tracking-wider text-muted">
              Biaya utang aktif
            </h2>
            <p className="mt-1 text-3xl font-semibold tabular-nums">{formatRupiah(q.data.totals.biayaUtangAktif)}</p>
            <p className="text-sm text-muted">Selisih total bayar dan dana cair dari {counted} pinjaman aktif dan lunas.</p>
          </section>
          {ORDER.map((status) => {
            const group = items.filter((l) => l.status === status);
            if (group.length === 0) return null;
            return (
              <section key={status} aria-labelledby={`s-${status}`}>
                <h2 id={`s-${status}`} className="mb-2 text-xs font-medium uppercase tracking-wider text-muted">
                  {LOAN_STATUS_LABEL[status]} ({group.length})
                </h2>
                <ul className="space-y-3">
                  {group.map((l) => (
                    <LoanCard key={l.id} loan={l} />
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

function LoanCard({ loan }: { loan: Loan }) {
  return (
    <li>
      <Link href={`/pinjaman/${loan.id}`} className="flex items-center gap-3 rounded-2xl border border-border bg-surface p-4 transition-colors hover:bg-surface-2">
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
          <p className="font-semibold tabular-nums">{formatRupiah(loan.metrics.biayaPinjaman)}</p>
        </div>
        <ChevronRight className="size-5 shrink-0 text-muted" aria-hidden />
      </Link>
    </li>
  );
}
