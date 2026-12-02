"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { describeError } from "@/lib/api/errors";
import { useCreateJoinPlanInvite, useRemoveJoinPlanMember, type JoinPlanDetail, type JoinPlanMember } from "@/lib/api/join-plans";
import { formatRupiah } from "@/lib/format";
import { formatDateShort } from "@/lib/month";

export function JoinPlanMembers({ plan }: { plan: JoinPlanDetail }) {
  const owner = plan.peranSaya === "pemilik";
  const remove = useRemoveJoinPlanMember(plan.id);
  const regenerate = useCreateJoinPlanInvite(plan.id);
  const [confirming, setConfirming] = useState<string | null>(null);
  const [removed, setRemoved] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  function confirmRemove(m: JoinPlanMember) {
    setError(null);
    remove.mutate(m.id, {
      onSuccess: (r) => {
        toast.success(`${m.nama} dikeluarkan. ${formatRupiah(r.dikembalikan)} dikembalikan.`);
        setConfirming(null);
        setRemoved(m.nama);
      },
      onError: (e) => setError(describeError(e)),
    });
  }

  return (
    <section aria-labelledby="jp-anggota" className="space-y-3">
      <div className="flex items-baseline justify-between gap-3 px-1">
        <h2 id="jp-anggota" className="text-base font-semibold">
          Anggota
        </h2>
        <p className="text-sm text-muted tabular-nums">
          Anggota {plan.jumlahAnggota}/{plan.maksAnggota}
        </p>
      </div>
      {removed ? (
        <div role="status" className="space-y-2 rounded-2xl bg-warning-soft px-4 py-3 text-sm text-warning">
          <p className="font-medium">Buat kode undangan baru agar {removed} tidak bisa bergabung lagi dengan kode lama.</p>
          {regenerate.isError ? <p role="alert">{describeError(regenerate.error)}</p> : null}
          <Button
            variant="secondary"
            disabled={regenerate.isPending}
            onClick={() =>
              regenerate.mutate(undefined, {
                onSuccess: () => {
                  toast.success("Kode undangan baru dibuat");
                  setRemoved(null);
                },
              })
            }
          >
            {regenerate.isPending ? "Membuat…" : "Buat kode baru"}
          </Button>
        </div>
      ) : null}
      <ul className="divide-y divide-border overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
        {plan.anggota.map((m) => {
          const ended = m.status !== "aktif";
          return (
            <li key={m.id} className="space-y-3 px-4 py-3">
              <div className="flex items-center gap-3">
                <div className="min-w-0 flex-1 space-y-1">
                  <p className="flex flex-wrap items-center gap-x-2 gap-y-1 font-medium">
                    <span className="break-words">{m.nama}</span>
                    {m.peran === "pemilik" ? <Badge tone="accent">Pemilik</Badge> : null}
                    {m.saya ? <Badge>Kamu</Badge> : null}
                    {ended ? <Badge tone="warning">Keluar</Badge> : null}
                  </p>
                  <p className="text-xs text-muted tabular-nums">
                    Bergabung {formatDateShort(m.bergabung)} · Setor {formatRupiah(m.totalSetor)} · Tarik {formatRupiah(m.totalTarik)}
                  </p>
                </div>
                <p className="shrink-0 text-right font-semibold tabular-nums">{formatRupiah(m.saldo)}</p>
                {owner && !ended && !m.saya && confirming !== m.id ? (
                  <Button
                    variant="ghost"
                    className="shrink-0"
                    aria-label={`Keluarkan ${m.nama}`}
                    onClick={() => {
                      setError(null);
                      setConfirming(m.id);
                    }}
                  >
                    Keluarkan
                  </Button>
                ) : null}
              </div>
              {confirming === m.id ? (
                <div role="group" aria-label={`Keluarkan ${m.nama}`} className="space-y-3 rounded-2xl bg-surface-2 p-3">
                  <p className="text-sm">
                    Keluarkan {m.nama}? Saldo {formatRupiah(m.saldo)} dikembalikan ke saldo utamanya.
                  </p>
                  {error ? (
                    <p role="alert" className="text-sm font-medium text-danger">
                      {error}
                    </p>
                  ) : null}
                  <div className="flex gap-3">
                    <Button variant="secondary" className="flex-1" disabled={remove.isPending} onClick={() => setConfirming(null)}>
                      Batal
                    </Button>
                    <Button variant="danger" className="flex-1" disabled={remove.isPending} onClick={() => confirmRemove(m)}>
                      {remove.isPending ? "Memproses…" : "Keluarkan"}
                    </Button>
                  </div>
                </div>
              ) : null}
            </li>
          );
        })}
      </ul>
    </section>
  );
}
