"use client";

import { useQueryClient } from "@tanstack/react-query";
import { Monitor, RefreshCw } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { logoutAll } from "@/lib/api/auth";
import { ApiError, describeError } from "@/lib/api/errors";
import { useRevokeSession, useSessions } from "@/lib/api/sessions";
import { formatClock } from "@/lib/format";

export function DevicesList() {
  const q = useSessions();
  const revoke = useRevokeSession();
  const router = useRouter();
  const qc = useQueryClient();
  const [confirmId, setConfirmId] = useState<string | null>(null);
  const [confirmAll, setConfirmAll] = useState(false);
  const [allPending, setAllPending] = useState(false);

  function onRevoke(id: string, label: string) {
    revoke.mutate(id, {
      onSuccess: () => toast.success(`${label} dikeluarkan`),
      onError: (e) => toast.error(e instanceof ApiError && e.status === 404 ? "Perangkat ini sudah keluar." : describeError(e)),
      onSettled: () => setConfirmId(null),
    });
  }

  async function onLogoutAll() {
    setAllPending(true);
    try {
      await logoutAll();
      navigator.serviceWorker?.controller?.postMessage({ type: "CLEAR_API_CACHE" });
      qc.clear();
      router.replace("/login");
    } catch (e) {
      toast.error(describeError(e));
      setAllPending(false);
    }
  }

  return (
    <Card index={4} aria-labelledby="dev-title">
      <h2 id="dev-title" className="text-base font-semibold">
        Perangkat
      </h2>
      <p className="mb-4 text-sm text-muted">
        Setiap browser atau aplikasi terpasang punya sesi sendiri, jadi keluar di satu perangkat tidak mengeluarkan yang lain. Tab di browser yang sama berbagi satu sesi. Sesi yang tidak dipakai selama 30 hari berakhir otomatis; selama app dibuka minimal sekali dalam 30 hari, Anda tidak perlu masuk lagi.
      </p>

      {q.isPending ? (
        <div aria-busy="true" className="space-y-3">
          <Skeleton className="h-16" />
          <Skeleton className="h-16" />
        </div>
      ) : q.isError ? (
        <div role="alert" className="space-y-3 rounded-lg bg-danger-soft p-4 text-sm text-danger">
          <p className="font-medium">Daftar perangkat belum bisa dimuat. {describeError(q.error)}</p>
          <Button variant="secondary" onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </div>
      ) : (
        <ul className="divide-y divide-border">
          {q.data.map((s) => (
            <li key={s.id} className="flex items-center gap-3 py-3">
              <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-surface-2 text-muted">
                <Monitor className="size-5" aria-hidden />
              </span>
              <div className="min-w-0 flex-1">
                <p className="flex flex-wrap items-center gap-2 font-medium">
                  <span className="truncate">{s.deviceLabel}</span>
                  {s.current ? <Badge tone="success">Perangkat ini</Badge> : null}
                </p>
                <p className="text-sm text-muted">
                  Terakhir aktif {formatClock(s.lastSeenAt)} · IP {s.ipLast}
                </p>
              </div>
              {!s.current ? (
                confirmId === s.id ? (
                  <div className="flex gap-2">
                    <Button variant="ghost" onClick={() => setConfirmId(null)}>
                      Batal
                    </Button>
                    <Button variant="danger" disabled={revoke.isPending} onClick={() => onRevoke(s.id, s.deviceLabel)}>
                      Ya, keluarkan
                    </Button>
                  </div>
                ) : (
                  <Button variant="secondary" aria-label={`Keluarkan ${s.deviceLabel}`} onClick={() => setConfirmId(s.id)}>
                    Keluarkan
                  </Button>
                )
              ) : null}
            </li>
          ))}
        </ul>
      )}

      <div className="mt-4 border-t border-border pt-4">
        {confirmAll ? (
          <div className="space-y-3">
            <p className="text-sm font-medium">Keluar dari semua perangkat, termasuk perangkat ini?</p>
            <div className="flex gap-3">
              <Button variant="secondary" onClick={() => setConfirmAll(false)}>
                Batal
              </Button>
              <Button variant="danger" onClick={() => void onLogoutAll()} disabled={allPending}>
                {allPending ? "Keluar…" : "Ya, keluar semua"}
              </Button>
            </div>
          </div>
        ) : (
          <Button variant="secondary" onClick={() => setConfirmAll(true)}>
            Keluar dari semua perangkat
          </Button>
        )}
      </div>
    </Card>
  );
}
