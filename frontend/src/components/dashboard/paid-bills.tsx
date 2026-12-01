"use client";

import { ChevronDown, RefreshCw } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { BillStatusBadge, Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { describeBillError, useBills, useUnmarkPaid, type BillItem } from "@/lib/api/bills";
import { describeError } from "@/lib/api/errors";
import type { Month } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

export function PaidBills({ bulan, count }: { bulan: Month; count: number }) {
  const [open, setOpen] = useState(false);
  const q = useBills(bulan, open);
  const unmark = useUnmarkPaid();
  const paid = (q.data?.items ?? []).filter((b) => b.status === "lunas" || b.status === "lebih_bayar");

  function onUndo(b: BillItem) {
    if (!b.manualLunas) return;
    unmark.mutate(b.manualLunas.id, {
      onSuccess: () => toast.success(`Tanda lunas ${b.platformName} ${formatMonth(b.bulan)} dibatalkan`),
      onError: (e) => toast.error(describeBillError(e)),
    });
  }

  return (
    <div className="mt-4 border-t border-border pt-3">
      <button
        type="button"
        aria-expanded={open}
        aria-controls="paid-bills-list"
        onClick={() => setOpen((o) => !o)}
        className="flex min-h-11 w-full items-center justify-between gap-3 rounded-xl px-1 text-sm font-medium text-muted transition-colors hover:text-text"
      >
        Sudah lunas ({count})
        <ChevronDown className={`size-4 transition-transform ${open ? "rotate-180" : ""}`} aria-hidden />
      </button>
      <div id="paid-bills-list" hidden={!open}>
        {q.isPending && open ? (
          <div aria-busy="true" className="space-y-2">
            <Skeleton className="h-12" />
            <Skeleton className="h-12" />
          </div>
        ) : q.isError ? (
          <div role="alert" className="space-y-3 rounded-2xl bg-danger-soft p-3 text-sm text-danger">
            <p className="font-medium">Daftar tagihan lunas belum bisa dimuat. {describeError(q.error)}</p>
            <Button variant="secondary" onClick={() => void q.refetch()}>
              <RefreshCw className="size-4" aria-hidden />
              Coba lagi
            </Button>
          </div>
        ) : (
          <ul className="divide-y divide-border">
            {paid.map((b) => (
              <li key={b.platformId} className="flex min-h-14 items-center gap-3 py-2">
                <span className="min-w-0 flex-1">
                  <span className="block truncate font-medium">{b.platformName}</span>
                  <span className="mt-0.5 flex flex-wrap items-center gap-2">
                    <BillStatusBadge status={b.status} />
                    {b.manualLunas ? <Badge>Ditandai manual</Badge> : null}
                  </span>
                  {b.manualLunas?.catatan ? <span className="mt-0.5 block truncate text-xs text-muted">{b.manualLunas.catatan}</span> : null}
                </span>
                <span className="font-semibold tabular-nums">{formatRupiah(b.rencana)}</span>
                {b.manualLunas ? (
                  <Button variant="ghost" disabled={unmark.isPending} aria-label={`Batalkan tanda lunas ${b.platformName}`} onClick={() => onUndo(b)}>
                    Batalkan
                  </Button>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  );
}
