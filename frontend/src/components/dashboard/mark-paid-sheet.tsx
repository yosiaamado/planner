"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Field, inputClass } from "@/components/ui/field";
import { Sheet } from "@/components/ui/sheet";
import { describeBillError, useMarkPaid, type BillItem } from "@/lib/api/bills";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

export function MarkPaidSheet({ bill, onClose }: { bill: BillItem | null; onClose: () => void }) {
  return (
    <Sheet
      open={bill !== null}
      onOpenChange={(o) => !o && onClose()}
      title="Tandai lunas?"
      description={bill ? `${bill.platformName} · ${formatMonth(bill.bulan)} · rencana ${formatRupiah(bill.rencana)}` : undefined}
    >
      {bill ? <MarkPaidForm key={bill.platformId + bill.bulan} bill={bill} onClose={onClose} /> : null}
    </Sheet>
  );
}

function MarkPaidForm({ bill, onClose }: { bill: BillItem; onClose: () => void }) {
  const mark = useMarkPaid();
  const [catatan, setCatatan] = useState("");
  const [error, setError] = useState<string | null>(null);

  function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (mark.isPending) return;
    setError(null);
    const note = catatan.trim();
    mark.mutate(
      { platformId: bill.platformId, bulan: bill.bulan, ...(note ? { catatan: note } : {}) },
      {
        onSuccess: () => {
          toast.success(`Tagihan ${bill.platformName} ${formatMonth(bill.bulan)} ditandai lunas`);
          onClose();
        },
        onError: (err) => setError(describeBillError(err)),
      },
    );
  }

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-4">
      <p className="text-sm text-muted">
        Tagihan dianggap lunas tanpa mencatat transaksi, jadi saldo tidak berubah. Pakai ini kalau pembayarannya tidak lewat rekening yang Anda catat. Bisa dibatalkan kapan saja.
      </p>
      {error ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {error}
        </div>
      ) : null}
      <Field label="Catatan (opsional)">
        {(p) => <textarea {...p} rows={2} maxLength={200} value={catatan} onChange={(e) => setCatatan(e.target.value)} className={`${inputClass} py-2`} />}
      </Field>
      <div className="flex gap-3">
        <Button variant="secondary" className="flex-1" onClick={onClose}>
          Batal
        </Button>
        <Button type="submit" className="flex-1" disabled={mark.isPending}>
          {mark.isPending ? "Menyimpan…" : "Ya, tandai lunas"}
        </Button>
      </div>
    </form>
  );
}
