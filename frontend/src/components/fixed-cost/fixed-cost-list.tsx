"use client";

import { Pencil, Plus, RefreshCw } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Money } from "@/components/ui/money";
import { PageHeader } from "@/components/ui/page-header";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import { describeError } from "@/lib/api/errors";
import { useFixedCosts, type FixedCost } from "@/lib/api/fixed-costs";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { FixedCostFormSheet } from "./fixed-cost-form-sheet";

function changeNote({ nominal, berikutnya }: FixedCost): string | null {
  if (!berikutnya) return nominal === 0 ? "Belum ada nominalnya" : null;
  if (berikutnya.nominal === 0) return `Berhenti mulai ${formatMonth(berikutnya.bulan)}`;
  return nominal === 0
    ? `Mulai ${formatMonth(berikutnya.bulan)}, ${formatRupiah(berikutnya.nominal)}`
    : `Jadi ${formatRupiah(berikutnya.nominal)} mulai ${formatMonth(berikutnya.bulan)}`;
}

export function FixedCostList() {
  const q = useFixedCosts();
  const [sheet, setSheet] = useState<{ open: boolean; item?: FixedCost }>({ open: false });
  const items = q.data?.items ?? [];
  const add = (
    <Button onClick={() => setSheet({ open: true })}>
      <Plus className="size-4" aria-hidden />
      Tambah biaya tetap
    </Button>
  );

  return (
    <div className="space-y-4 lg:space-y-6">
      <PageHeader
        title="Biaya tetap"
        eyebrow="Sama tiap bulan"
        description="Kos, internet, asuransi, dan biaya lain yang nominalnya sama tiap bulan. Isi sekali, Rencana dan Simulasi ikut terisi untuk bulan-bulan berikutnya."
        actions={add}
      />

      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat biaya tetap" className="space-y-3">
          <Skeleton className="h-20 rounded-3xl" />
          <Skeleton className="h-20 rounded-3xl" />
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Biaya tetap belum bisa dimuat" description={describeError(q.error)}>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </StatePanel>
      ) : items.length === 0 ? (
        <StatePanel kind="empty" title="Belum ada biaya tetap" description="Tambahkan kos atau tagihan yang nominalnya sama tiap bulan.">
          {add}
        </StatePanel>
      ) : (
        <section aria-label="Daftar biaya tetap" className="overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
          <ul className="divide-y divide-border">
            {items.map((item) => {
              const notes = [changeNote(item), item.tanggalJatuhTempo ? `Jatuh tempo tanggal ${item.tanggalJatuhTempo}` : null].filter(Boolean);
              return (
                <li key={item.platformId} className="flex items-center gap-3 px-5 py-3">
                  <div className="min-w-0 flex-1">
                    <p className="truncate font-medium">{item.name}</p>
                    {notes.length > 0 ? <p className="text-sm text-muted">{notes.join(" · ")}</p> : null}
                  </div>
                  <Money value={item.nominal} className="font-medium" />
                  <Button variant="ghost" aria-label={`Ubah ${item.name}`} className="px-3" onClick={() => setSheet({ open: true, item })}>
                    <Pencil className="size-4" aria-hidden />
                  </Button>
                </li>
              );
            })}
          </ul>
          <p className="flex items-baseline justify-between gap-3 border-t border-border-strong bg-surface-2 px-5 py-4">
            <span className="text-sm text-muted">Total {formatMonth(q.data.bulanIni)}</span>
            <Money value={items.reduce((sum, i) => sum + i.nominal, 0)} className="text-lg font-semibold" />
          </p>
        </section>
      )}

      {q.data ? (
        <FixedCostFormSheet
          key={sheet.item?.platformId ?? "new"}
          open={sheet.open}
          onOpenChange={(open) => setSheet((s) => ({ ...s, open }))}
          item={sheet.item}
          bulanIni={q.data.bulanIni}
          bulanTerakhir={q.data.bulanTerakhir}
        />
      ) : null}
    </div>
  );
}
