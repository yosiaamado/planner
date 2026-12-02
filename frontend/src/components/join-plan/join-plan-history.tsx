"use client";

import { Trash2 } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { IconButton } from "@/components/ui/icon-button";
import { StatePanel } from "@/components/ui/state-panel";
import { describeError } from "@/lib/api/errors";
import { useDeleteJoinPlanEntry, type JoinPlanEntry } from "@/lib/api/join-plans";
import { formatRupiah } from "@/lib/format";
import { formatDateShort } from "@/lib/month";
import { cn } from "@/lib/utils";

export function JoinPlanHistory({ planId, entries }: { planId: string; entries: JoinPlanEntry[] }) {
  const del = useDeleteJoinPlanEntry(planId);
  const [confirming, setConfirming] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  return (
    <section aria-labelledby="jp-riwayat-setoran" className="space-y-3">
      <h2 id="jp-riwayat-setoran" className="px-1 text-base font-semibold">
        Riwayat setoran
      </h2>
      {entries.length === 0 ? (
        <StatePanel kind="empty" title="Belum ada setoran" description="Setoran pertama akan muncul di sini." />
      ) : (
        <ul className="divide-y divide-border overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
          {entries.map((e) => (
            <li key={e.id} className="space-y-3 px-4 py-3">
              <div className="flex items-center gap-2">
                <div className="min-w-0 flex-1 space-y-1">
                  <p className="flex flex-wrap items-center gap-x-2 gap-y-1 font-medium">
                    <span>{e.tipe === "setor" ? "Setor" : "Tarik"}</span>
                    <span className="break-words text-sm font-normal text-muted">{e.nama}</span>
                    {e.sistem ? <Badge>Sistem</Badge> : null}
                  </p>
                  <p className="break-words text-sm text-muted">
                    {formatDateShort(e.tanggal)}
                    {e.keterangan ? ` · ${e.keterangan}` : ""}
                  </p>
                </div>
                <p className={cn("shrink-0 text-right font-semibold tabular-nums", e.tipe === "setor" ? "text-success" : "text-danger")}>
                  {e.tipe === "setor" ? "+" : "-"}
                  {formatRupiah(e.nominal)}
                </p>
                {e.bisaDihapus && confirming !== e.id ? (
                  <IconButton
                    label={`Hapus catatan ${formatDateShort(e.tanggal)} ${formatRupiah(e.nominal)}`}
                    variant="ghost"
                    onClick={() => {
                      setError(null);
                      setConfirming(e.id);
                    }}
                  >
                    <Trash2 className="size-4" aria-hidden />
                  </IconButton>
                ) : null}
              </div>
              {confirming === e.id ? (
                <div role="group" aria-label="Hapus catatan" className="space-y-3 rounded-2xl bg-surface-2 p-3">
                  <p className="text-sm">Hapus catatan ini?</p>
                  {error ? (
                    <p role="alert" className="text-sm font-medium text-danger">
                      {error}
                    </p>
                  ) : null}
                  <div className="flex gap-3">
                    <Button variant="secondary" className="flex-1" disabled={del.isPending} onClick={() => setConfirming(null)}>
                      Batal
                    </Button>
                    <Button
                      variant="danger"
                      className="flex-1"
                      disabled={del.isPending}
                      onClick={() =>
                        del.mutate(e.id, {
                          onSuccess: () => {
                            toast.success("Catatan dihapus");
                            setConfirming(null);
                          },
                          onError: (err) => setError(describeError(err)),
                        })
                      }
                    >
                      {del.isPending ? "Menghapus…" : "Hapus"}
                    </Button>
                  </div>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
