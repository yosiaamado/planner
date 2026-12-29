"use client";

import { cn } from "@/lib/utils";
import { ArrowLeft, Pencil, RefreshCw, Trash2 } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { Badge, BillStatusBadge } from "@/components/ui/badge";
import { StatePanel } from "@/components/ui/state-panel";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { ApiError, describeError } from "@/lib/api/errors";
import { LOAN_STATUS_LABEL, LOAN_TIPE_LABEL, useDeleteLoan, useLoan, useLoanStatus, type Loan } from "@/lib/api/loans";
import { usePlatforms } from "@/lib/api/platforms";
import type { LoanStatus } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { LoanFormSheet } from "./loan-form-sheet";
import { LOAN_TONE } from "./loan-list";
import { LoanMetrics } from "./loan-metrics";

const ACTIONS: Record<LoanStatus, { to: LoanStatus; label: string; variant: "primary" | "secondary" }[]> = {
  rencana: [{ to: "aktif", label: "Aktifkan", variant: "primary" }, { to: "batal", label: "Batalkan", variant: "secondary" }],
  aktif: [{ to: "rencana", label: "Kembalikan ke rencana", variant: "secondary" }, { to: "batal", label: "Batalkan", variant: "secondary" }],
  batal: [{ to: "rencana", label: "Kembalikan ke rencana", variant: "primary" }],
  lunas: [],
};

const STATUS_HINT: Record<LoanStatus, string> = {
  rencana: "Belum masuk ke Rencana bulanan. Aktifkan untuk membuat pencairan dan cicilannya.",
  aktif: "Pencairan dan cicilan sudah masuk ke Rencana. Mengembalikan ke rencana atau membatalkan akan menghapusnya.",
  lunas: "Semua cicilan sudah terbayar. Status lunas diatur otomatis dari transaksi.",
  batal: "Dibatalkan, tidak masuk ke Rencana. Bisa dikembalikan ke rencana.",
};

export function LoanDetail({ id }: { id: string }) {
  const q = useLoan(id);
  const platforms = usePlatforms(true);
  const [editing, setEditing] = useState(false);
  const [deleting, setDeleting] = useState(false);

  if (q.isPending) {
    return (
      <div aria-busy="true" aria-label="Memuat pinjaman" className="space-y-4">
        <Skeleton className="h-10 w-64" />
        <Skeleton className="h-40 rounded-3xl" />
        <Skeleton className="h-64 rounded-3xl" />
      </div>
    );
  }
  if (q.isError) {
    const notFound = q.error instanceof ApiError && q.error.status === 404;
    return (
      <StatePanel
        kind="error"
        className="mx-auto max-w-md"
        title={notFound ? "Pinjaman tidak ditemukan" : "Pinjaman belum bisa dimuat"}
        description={notFound ? "Pinjaman ini mungkin sudah dihapus." : describeError(q.error)}
      >
        {notFound ? (
          <Link href="/pinjaman" className="inline-flex min-h-11 items-center rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg">
            Ke daftar pinjaman
          </Link>
        ) : (
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        )}
      </StatePanel>
    );
  }

  const loan = q.data;
  const dueDay = platforms.data?.find((p) => p.id === loan.platformCicilanId)?.tanggalJatuhTempo;
  const name = (pid: string) => platforms.data?.find((p) => p.id === pid)?.name ?? "—";

  return (
    <div className="space-y-4 lg:space-y-6">
      <div>
        <Link href="/pinjaman" className="mb-3 inline-flex min-h-11 items-center gap-1.5 text-sm font-medium text-muted hover:text-text">
          <ArrowLeft className="size-4" aria-hidden />
          Semua pinjaman
        </Link>
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h1 className="text-[1.75rem] font-semibold leading-tight tracking-tight">{loan.nama}</h1>
            <p className="mt-1 flex flex-wrap items-center gap-2 text-sm text-muted">
              <Badge tone={LOAN_TONE[loan.status]}>{LOAN_STATUS_LABEL[loan.status]}</Badge>
              <Badge>{LOAN_TIPE_LABEL[loan.tipe]}</Badge>
              <span>Cair {formatMonth(loan.bulanCair)}</span>
            </p>
          </div>
          <Button variant="secondary" onClick={() => setEditing(true)}>
            <Pencil className="size-4" aria-hidden />
            Ubah
          </Button>
        </div>
      </div>

      <StatusPanel loan={loan} />

      <div className="grid grid-cols-1 gap-4 lg:grid-cols-5">
        <Card index={1} aria-labelledby="ringkasan" className="min-w-0 lg:col-span-2">
          <h2 id="ringkasan" className="sr-only">Ringkasan biaya</h2>
          <LoanMetrics loan={loan} hero />
          <dl className="mt-4 space-y-2 border-t border-border pt-4 text-sm">
            <div className="flex justify-between gap-3"><dt className="text-muted">Platform pencairan</dt><dd className="font-medium">{name(loan.platformCairId)}</dd></div>
            <div className="flex justify-between gap-3"><dt className="text-muted">Platform cicilan</dt><dd className="font-medium">{name(loan.platformCicilanId)}</dd></div>
            <div className="flex justify-between gap-3"><dt className="text-muted">Jatuh tempo</dt><dd className="font-medium">{dueDay ? `Tanggal ${dueDay} tiap bulan` : "Belum diatur"}</dd></div>
            {loan.catatan ? <div className="flex justify-between gap-3"><dt className="text-muted">Catatan</dt><dd className="text-right">{loan.catatan}</dd></div> : null}
          </dl>
        </Card>

        <Card index={2} aria-labelledby="jadwal" className="min-w-0 lg:col-span-3">
          <h2 id="jadwal" className="text-base font-semibold">Jadwal pembayaran</h2>
          <div className="mt-3">
            <table className="w-full text-sm">
              <thead className="sr-only sm:not-sr-only">
                <tr className="text-xs text-muted">
                  <th scope="col" className="py-2 text-left font-medium">Bulan</th>
                  <th scope="col" className="py-2 text-right font-medium">Cicilan</th>
                  <th scope="col" className="py-2 text-right font-medium">Sisa utang</th>
                  <th scope="col" className="py-2 text-right font-medium">Tagihan</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {loan.schedule.map((r) => (
                  <tr key={r.bulan} className="grid grid-cols-1 gap-y-1 py-3 sm:table-row sm:py-0">
                    <th scope="row" className="text-left font-semibold sm:py-2.5 sm:font-medium">{formatMonth(r.bulan)}</th>
                    <td data-label="Cicilan" className={CELL}>{formatRupiah(r.nominal)}</td>
                    <td data-label="Sisa utang" className={CELL}>{formatRupiah(r.sisaUtangSetelah)}</td>
                    <td data-label="Tagihan" className={cn(CELL, "sm:tabular-nums")}>
                      {r.billStatus ? <BillStatusBadge status={r.billStatus} /> : <span className="text-muted">–</span>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      </div>

      <div className="border-t border-border pt-4">
        <Button variant="ghost" className="text-danger hover:text-danger" onClick={() => setDeleting(true)}>
          <Trash2 className="size-4" aria-hidden />
          Hapus pinjaman
        </Button>
      </div>

      <LoanFormSheet key={`${editing}-${loan.id}-${loan.metrics.totalDibayar}`} open={editing} onOpenChange={setEditing} loan={loan} />
      <DeleteSheet loan={loan} open={deleting} onOpenChange={setDeleting} />
    </div>
  );
}

// Phones stack each month as a small card (labels come from data-label); sm+ is a real table.
const CELL =
  "flex items-center justify-between gap-3 tabular-nums before:text-xs before:text-muted before:content-[attr(data-label)] sm:table-cell sm:py-2.5 sm:text-right sm:before:content-none";

function StatusPanel({ loan }: { loan: Loan }) {
  const change = useLoanStatus(loan.id);
  const [error, setError] = useState<string | null>(null);
  return (
    <Card index={0} aria-labelledby="status-title" className="space-y-3">
      <h2 id="status-title" className="text-base font-semibold">Status: {LOAN_STATUS_LABEL[loan.status]}</h2>
      <p className="text-sm text-muted">{STATUS_HINT[loan.status]}</p>
      {error ? <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">{error}</div> : null}
      {ACTIONS[loan.status].length > 0 ? (
        <div className="flex flex-wrap gap-2">
          {ACTIONS[loan.status].map((a) => (
            <Button
              key={a.to}
              variant={a.variant}
              disabled={change.isPending}
              onClick={() => {
                setError(null);
                change.mutate(a.to, {
                  onSuccess: () => toast.success(`${loan.nama}: status ${LOAN_STATUS_LABEL[a.to].toLowerCase()}`),
                  onError: (e) => setError(e instanceof ApiError && e.code === "LOAN_STATUS_TRANSITION" ? "Perubahan status ini tidak diizinkan dari status sekarang. Muat ulang halaman." : describeError(e)),
                });
              }}
            >
              {a.label}
            </Button>
          ))}
        </div>
      ) : null}
    </Card>
  );
}

function DeleteSheet({ loan, open, onOpenChange }: { loan: Loan; open: boolean; onOpenChange: (o: boolean) => void }) {
  const del = useDeleteLoan();
  const router = useRouter();
  const [error, setError] = useState<string | null>(null);
  return (
    <Sheet open={open} onOpenChange={onOpenChange} title="Hapus pinjaman?" description={loan.nama}>
      <div className="space-y-4">
        <p className="text-sm text-muted">Pencairan dan cicilan dari pinjaman ini ikut dihapus dari Rencana. Isian manual di sel yang sama tidak terpengaruh. Tindakan ini tidak bisa diurungkan.</p>
        {error ? <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">{error}</div> : null}
        <div className="flex gap-3">
          <Button variant="secondary" className="flex-1" onClick={() => onOpenChange(false)}>Batal</Button>
          <Button
            variant="danger"
            className="flex-1"
            disabled={del.isPending}
            onClick={() =>
              del.mutate(loan.id, {
                onSuccess: () => {
                  toast.success(`${loan.nama} dihapus`);
                  router.replace("/pinjaman");
                },
                onError: (e) => setError(describeError(e)),
              })
            }
          >
            {del.isPending ? "Menghapus…" : "Ya, hapus"}
          </Button>
        </div>
      </div>
    </Sheet>
  );
}
