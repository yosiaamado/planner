"use client";

import { ChevronDown, Trash2 } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Money } from "@/components/ui/money";
import { describeError } from "@/lib/api/errors";
import { useDeleteScenario, useScenarios, type SavedScenario } from "@/lib/api/simulation";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

export function SavedScenarios({ canLoad, onLoad }: { canLoad: boolean; onLoad: (s: SavedScenario) => void }) {
  const q = useScenarios();
  const del = useDeleteScenario();
  const [confirming, setConfirming] = useState<string | null>(null);

  if (q.isPending) return null;
  if (q.isError) {
    return (
      <p role="alert" className="rounded-xl bg-surface-2 px-4 py-3 text-sm text-muted">
        Skenario tersimpan belum bisa dimuat. {describeError(q.error)}{" "}
        <button type="button" className="font-semibold text-accent-text underline underline-offset-2" onClick={() => void q.refetch()}>
          Coba lagi
        </button>
      </p>
    );
  }
  if (q.data.length === 0) return null;

  return (
    <details className="group rounded-3xl border border-border bg-surface shadow-card">
      <summary className="flex min-h-14 cursor-pointer list-none items-center justify-between gap-3 px-5 text-sm font-semibold [&::-webkit-details-marker]:hidden">
        <span>Skenario tersimpan</span>
        <span className="flex items-center gap-2 text-xs font-medium text-muted">
          {q.data.length}
          <ChevronDown className="size-4 text-muted transition-transform duration-150 group-open:rotate-180 motion-reduce:transition-none" aria-hidden />
        </span>
      </summary>
      <ul className="divide-y divide-border border-t border-border">
        {q.data.map((s) => (
          <li key={s.id} className="space-y-3 px-5 py-4">
            <div className="min-w-0">
              <p className="truncate font-medium">{s.nama}</p>
              <p className="text-sm text-muted">
                Terendah <Money value={s.hasilRingkas.saldoTerendah.saldo} /> ({formatMonth(s.hasilRingkas.saldoTerendah.bulan)}) · biaya utang {formatRupiah(s.hasilRingkas.totalBiayaUtang)}
              </p>
            </div>
            <div className="flex flex-wrap gap-2">
              <Button variant="secondary" onClick={() => onLoad(s)} disabled={!canLoad} aria-label={`Muat ${s.nama}`}>
                Muat
              </Button>
              {confirming === s.id ? (
                <>
                  <Button
                    variant="danger"
                    disabled={del.isPending}
                    onClick={() =>
                      del.mutate(s.id, {
                        onSuccess: () => toast.success("Skenario dihapus"),
                        onError: (e) => toast.error(describeError(e)),
                        onSettled: () => setConfirming(null),
                      })
                    }
                  >
                    Ya, hapus {s.nama}
                  </Button>
                  <Button variant="ghost" onClick={() => setConfirming(null)}>
                    Batal
                  </Button>
                </>
              ) : (
                <Button variant="ghost" onClick={() => setConfirming(s.id)} aria-label={`Hapus ${s.nama}`}>
                  <Trash2 className="size-4" aria-hidden />
                  Hapus
                </Button>
              )}
            </div>
          </li>
        ))}
      </ul>
      {!canLoad ? <p className="border-t border-border px-4 py-3 text-xs text-muted">Hapus satu skenario di bawah untuk memuat yang tersimpan (maksimal 4).</p> : null}
    </details>
  );
}
