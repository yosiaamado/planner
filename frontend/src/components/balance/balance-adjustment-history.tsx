"use client";

import { RefreshCw, Trash2 } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { IconButton } from "@/components/ui/icon-button";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import { useBalanceAdjustments, useDeleteBalanceAdjustment, type BalanceAdjustment } from "@/lib/api/balance-adjustments";
import { describeError } from "@/lib/api/errors";
import { formatRupiah } from "@/lib/format";
import { formatDateShort, formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";

export function BalanceAdjustmentHistory() {
  const q = useBalanceAdjustments();
  const [deleting, setDeleting] = useState<BalanceAdjustment | null>(null);

  if (q.isPending) return <Skeleton aria-busy="true" aria-label="Memuat penyesuaian saldo" className="h-24 rounded-3xl" />;
  if (q.isError) {
    return (
      <StatePanel kind="error" title="Penyesuaian saldo belum bisa dimuat" description={describeError(q.error)}>
        <Button onClick={() => void q.refetch()}>
          <RefreshCw className="size-4" aria-hidden />
          Coba lagi
        </Button>
      </StatePanel>
    );
  }
  if (q.data.length === 0) return null;

  return (
    <section aria-labelledby="balance-history-title" className="space-y-2">
      <h2 id="balance-history-title" className="px-1 text-xs font-medium uppercase tracking-wider text-muted">
        Penyesuaian saldo
      </h2>
      <ul className="divide-y divide-border overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
        {q.data.map((a) => (
          <li key={a.id} className="flex items-center gap-2 px-4 py-3">
            <div className="min-w-0 flex-1 space-y-1">
              <p className="flex flex-wrap items-center gap-x-2 gap-y-1 font-medium">
                <span>{formatDateShort(a.tanggal)}</span>
                <Badge className="whitespace-nowrap">Anggaran {formatMonth(a.bulanAnggaran)}</Badge>
                {a.perluDitinjau ? (
                  <Badge tone="warning" className="whitespace-nowrap">
                    Perlu ditinjau
                  </Badge>
                ) : null}
              </p>
              <p className="text-sm text-muted tabular-nums">
                Nyata {formatRupiah(a.saldoNyata)} · Tercatat {formatRupiah(a.saldoTercatat)}
              </p>
              {a.catatan ? <p className="truncate text-sm text-muted">{a.catatan}</p> : null}
              {a.perluDitinjau ? <p className="text-sm text-warning">Transaksi sebelum tanggal ini berubah. Hapus lalu sesuaikan ulang.</p> : null}
            </div>
            <p className={cn("shrink-0 text-right font-semibold tabular-nums", a.selisih > 0 && "text-success", a.selisih < 0 && "text-danger")}>
              {a.selisih > 0 ? "+" : ""}
              {formatRupiah(a.selisih)}
            </p>
            <IconButton label={`Hapus penyesuaian ${formatDateShort(a.tanggal)}`} variant="ghost" onClick={() => setDeleting(a)}>
              <Trash2 className="size-4" aria-hidden />
            </IconButton>
          </li>
        ))}
      </ul>
      <DeleteSheet adjustment={deleting} onClose={() => setDeleting(null)} />
    </section>
  );
}

function DeleteSheet({ adjustment, onClose }: { adjustment: BalanceAdjustment | null; onClose: () => void }) {
  const del = useDeleteBalanceAdjustment();
  const [error, setError] = useState<string | null>(null);

  function close() {
    setError(null);
    onClose();
  }

  return (
    <Sheet
      open={adjustment !== null}
      onOpenChange={(o) => !o && close()}
      title="Hapus penyesuaian?"
      description={adjustment ? `${formatDateShort(adjustment.tanggal)} · selisih ${formatRupiah(adjustment.selisih)}` : undefined}
    >
      <div className="space-y-4">
        <p className="text-sm text-muted">Saldo dan proyeksi dihitung ulang seperti sebelum penyesuaian ini dibuat.</p>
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
              adjustment &&
              del.mutate(adjustment.id, {
                onSuccess: () => {
                  toast.success("Penyesuaian dihapus");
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
