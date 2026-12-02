"use client";

import { Copy, MessageCircle } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { describeError } from "@/lib/api/errors";
import { useCreateJoinPlanInvite, useJoinPlanInvite, useRevokeJoinPlanInvite } from "@/lib/api/join-plans";
import { formatClock } from "@/lib/format";
import { formatDateShort, todayJakarta } from "@/lib/month";

function formatExpiry(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return "";
  const time = new Intl.DateTimeFormat("id-ID", { timeZone: "Asia/Jakarta", hour: "2-digit", minute: "2-digit", hour12: false }).format(d).replace(".", ":");
  return `${formatDateShort(todayJakarta(d))}, ${time}`;
}

const linkButton =
  "inline-flex min-h-11 items-center justify-center gap-2 rounded-xl border border-border-strong bg-surface-2 px-4 text-sm font-semibold text-text transition-colors hover:bg-surface-3";

export function JoinPlanInvite({ planId, nama }: { planId: string; nama: string }) {
  const q = useJoinPlanInvite(planId, true);
  const create = useCreateJoinPlanInvite(planId);
  const revoke = useRevokeJoinPlanInvite(planId);
  const invite = q.data?.undangan ?? null;
  const url = invite ? `${window.location.origin}${invite.path}` : "";
  const error = q.isError ? describeError(q.error) : create.isError ? describeError(create.error) : revoke.isError ? describeError(revoke.error) : null;
  const busy = create.isPending || revoke.isPending;

  async function copy() {
    try {
      await navigator.clipboard.writeText(url);
      toast.success("Link disalin");
    } catch {
      toast.error("Link belum bisa disalin. Salin manual dari kode di atas.");
    }
  }

  return (
    <Card as="section" aria-labelledby="jp-undang" className="space-y-4">
      <h2 id="jp-undang" className="text-base font-semibold">
        Undang anggota
      </h2>
      {error ? (
        <p role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {error}
        </p>
      ) : null}
      {q.isPending ? (
        <p className="text-sm text-muted">Memuat kode undangan…</p>
      ) : invite ? (
        <>
          <div>
            <p aria-label={`Kode undangan ${invite.kode}`} className="font-mono text-3xl font-semibold tracking-[0.3em]">
              {invite.kode}
            </p>
            <p className="mt-1 text-sm text-muted">Berlaku sampai {formatExpiry(invite.kedaluwarsa) || formatClock(invite.kedaluwarsa)}</p>
          </div>
          <div className="flex flex-wrap gap-2">
            <Button variant="secondary" onClick={() => void copy()}>
              <Copy className="size-4" aria-hidden />
              Salin link
            </Button>
            <a
              className={linkButton}
              href={`https://wa.me/?text=${encodeURIComponent(`Yuk gabung Join Plan "${nama}": ${url}`)}`}
              target="_blank"
              rel="noopener noreferrer"
            >
              <MessageCircle className="size-4" aria-hidden />
              Bagikan ke WhatsApp
            </a>
          </div>
          <div className="flex flex-wrap gap-2">
            <Button variant="ghost" disabled={busy} onClick={() => create.mutate()}>
              Buat kode baru
            </Button>
            <Button variant="ghost" disabled={busy} onClick={() => revoke.mutate()}>
              Nonaktifkan
            </Button>
          </div>
        </>
      ) : (
        <>
          <p className="text-sm text-muted">Belum ada kode undangan aktif.</p>
          <Button disabled={busy} onClick={() => create.mutate()}>
            {create.isPending ? "Membuat…" : "Buat kode undangan"}
          </Button>
        </>
      )}
    </Card>
  );
}
