"use client";

import { Plus, RefreshCw, Trash2 } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { IconButton } from "@/components/ui/icon-button";
import { PageHeader } from "@/components/ui/page-header";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { Stat } from "@/components/ui/stat";
import { StatePanel } from "@/components/ui/state-panel";
import { describeError } from "@/lib/api/errors";
import { useDeleteSavingsEntry, useSavings, type SavingsEntry } from "@/lib/api/savings";
import { formatRupiah } from "@/lib/format";
import { formatDateShort, formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";
import { SavingsEntryInline } from "./savings-entry-inline";

export function SavingsView() {
  const q = useSavings();
  const [adding, setAdding] = useState(false);
  const tileRef = useRef<HTMLButtonElement>(null);
  const wasAdding = useRef(false);
  useEffect(() => {
    if (wasAdding.current && !adding) tileRef.current?.focus();
    wasAdding.current = adding;
  }, [adding]);
  const [deleting, setDeleting] = useState<SavingsEntry | null>(null);

  return (
    <div className="space-y-4 lg:space-y-6">
      <PageHeader title="Tabungan" description="Uang yang dipisahkan dari saldo utama." />
      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat tabungan" className="space-y-3">
          <Skeleton className="h-40 rounded-3xl" />
          <Skeleton className="h-64 rounded-3xl" />
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Tabungan belum bisa dimuat" description={describeError(q.error)}>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </StatePanel>
      ) : (
        <>
          <Card index={0}>
            <Stat label="Saldo tabungan" amount={q.data.saldo} format={formatRupiah} caption={`Saldo awal ${formatRupiah(q.data.saldoAwal)}`} />
          </Card>
          {adding ? (
            <SavingsEntryInline onDone={() => setAdding(false)} onCancel={() => setAdding(false)} />
          ) : (
            <button
              ref={tileRef}
              type="button"
              onClick={() => setAdding(true)}
              className="flex min-h-20 w-full items-center justify-center gap-2 rounded-2xl border-2 border-dashed border-border-strong text-sm font-semibold text-muted transition-colors hover:border-accent hover:bg-accent-soft hover:text-accent-text"
            >
              <Plus className="size-5" aria-hidden />
              Tambah setor/tarik
            </button>
          )}
          {q.data.entries.length === 0 ? (
            <StatePanel kind="empty" title="Belum ada catatan tabungan." description="Catat setoran pertama Anda, atau isi rencana setor di halaman Rencana." />
          ) : (
            <ul className="divide-y divide-border overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
              {q.data.entries.map((e) => (
                <li key={e.id} className="flex items-center gap-2 px-4 py-3">
                  <div className="min-w-0 flex-1 space-y-1">
                    <p className="flex flex-wrap items-center gap-x-2 gap-y-1 font-medium">
                      <span>{e.tipe === "setor" ? "Setor" : "Tarik"}</span>
                      <span className="text-sm font-normal text-muted">{formatDateShort(e.tanggal)}</span>
                      {e.dariRencana ? <Badge tone="accent" className="whitespace-nowrap">Dari rencana</Badge> : null}
                    </p>
                    <p className="truncate text-sm text-muted">
                      {e.keterangan ? `${e.keterangan} · ` : ""}Anggaran {formatMonth(e.bulanAnggaran)}
                    </p>
                    <p className="text-xs text-muted tabular-nums">Saldo {formatRupiah(e.saldoSetelah)}</p>
                  </div>
                  <p className={cn("shrink-0 text-right font-semibold tabular-nums", e.tipe === "setor" ? "text-success" : "text-danger")}>
                    {e.tipe === "setor" ? "+" : "-"}
                    {formatRupiah(e.nominal)}
                  </p>
                  <IconButton label={`Hapus catatan ${formatDateShort(e.tanggal)} ${formatRupiah(e.nominal)}`} variant="ghost" onClick={() => setDeleting(e)}>
                    <Trash2 className="size-4" aria-hidden />
                  </IconButton>
                </li>
              ))}
            </ul>
          )}
        </>
      )}
      <DeleteSheet entry={deleting} onClose={() => setDeleting(null)} />
    </div>
  );
}

function DeleteSheet({ entry, onClose }: { entry: SavingsEntry | null; onClose: () => void }) {
  const del = useDeleteSavingsEntry();
  const [error, setError] = useState<string | null>(null);

  function close() {
    setError(null);
    onClose();
  }

  return (
    <Sheet open={entry !== null} onOpenChange={(o) => !o && close()} title="Hapus catatan ini?" description={entry ? `${entry.tipe === "setor" ? "Setor" : "Tarik"} ${formatRupiah(entry.nominal)} · ${formatDateShort(entry.tanggal)}` : undefined}>
      <div className="space-y-4">
        {entry?.dariRencana ? <p className="text-sm text-muted">Centang rencana setor di bulan ini juga akan dibatalkan.</p> : null}
        {error ? (
          <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
            {error}
          </div>
        ) : null}
        <div className="flex gap-3">
          <Button variant="secondary" className="flex-1" onClick={close}>
            Batal
          </Button>
          <Button
            variant="danger"
            className="flex-1"
            disabled={del.isPending}
            onClick={() =>
              entry &&
              del.mutate(entry.id, {
                onSuccess: () => {
                  toast.success("Catatan dihapus");
                  close();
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
