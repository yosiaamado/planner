"use client";

import { Copy, MessageCircle, X } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Field, Input } from "@/components/ui/field";
import { IconButton } from "@/components/ui/icon-button";
import { ApiError, describeError } from "@/lib/api/errors";
import {
  useAddJoinPlanEmail,
  useCreateJoinPlanInvite,
  useJoinPlanEmails,
  useJoinPlanInvite,
  useRemoveJoinPlanEmail,
  useRevokeJoinPlanInvite,
} from "@/lib/api/join-plans";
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

function InvitedEmails({ planId }: { planId: string }) {
  const q = useJoinPlanEmails(planId);
  const add = useAddJoinPlanEmail(planId);
  const remove = useRemoveJoinPlanEmail(planId);
  const [email, setEmail] = useState("");
  const emails = q.data?.emails ?? [];
  const maks = q.data?.maks ?? 50;
  const full = emails.length >= maks;
  const addError = add.error instanceof ApiError ? add.error : null;
  const fieldError = addError?.errors?.email?.[0];
  const formError = add.isError && !fieldError ? describeError(add.error) : null;

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    const value = email.trim();
    if (!value || add.isPending) return;
    add.mutate(value, { onSuccess: () => setEmail("") });
  }

  return (
    <div className="space-y-3 border-t border-border pt-4">
      <div className="flex items-baseline justify-between gap-2">
        <h3 id="jp-emails" className="text-sm font-semibold">
          Email yang diundang
        </h3>
        {q.data ? <span className="text-xs tabular-nums text-muted">{emails.length}/{maks}</span> : null}
      </div>
      <p className="text-sm text-muted">Hanya akun dengan email di daftar ini yang bisa gabung.</p>
      {q.isPending ? (
        <p className="text-sm text-muted">Memuat daftar email…</p>
      ) : q.isError ? (
        <div className="flex flex-wrap items-center gap-2">
          <p role="alert" className="text-sm font-medium text-danger">
            {describeError(q.error)}
          </p>
          <Button variant="ghost" onClick={() => void q.refetch()}>
            Coba lagi
          </Button>
        </div>
      ) : emails.length === 0 ? (
        <p className="text-sm text-muted">Belum ada email yang diundang.</p>
      ) : (
        <ul aria-labelledby="jp-emails" className="divide-y divide-border">
          {emails.map((e) => (
            <li key={e.id} className="flex items-center gap-2 py-1.5">
              <span className="min-w-0 flex-1 break-all text-sm">{e.email}</span>
              <Badge tone={e.status === "bergabung" ? "success" : "neutral"}>{e.status === "bergabung" ? "Sudah gabung" : "Menunggu"}</Badge>
              <IconButton label={`Hapus ${e.email}`} variant="ghost" size="sm" disabled={remove.isPending} onClick={() => remove.mutate(e.id)}>
                <X className="size-4" aria-hidden />
              </IconButton>
            </li>
          ))}
        </ul>
      )}
      {remove.isError ? (
        <p role="alert" className="text-sm font-medium text-danger">
          {describeError(remove.error)}
        </p>
      ) : null}
      <form onSubmit={onSubmit} noValidate aria-label="Tambah email undangan" className="space-y-3">
        <Field label="Tambah email" error={fieldError}>
          {(p) => (
            <Input
              {...p}
              type="email"
              name="email"
              autoComplete="off"
              inputMode="email"
              maxLength={254}
              placeholder="nama@email.com"
              value={email}
              onChange={(e) => {
                setEmail(e.target.value);
                if (add.isError) add.reset();
              }}
            />
          )}
        </Field>
        {formError ? (
          <p role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
            {formError}
          </p>
        ) : null}
        <Button type="submit" variant="secondary" disabled={add.isPending || full || !email.trim()}>
          {add.isPending ? "Menambahkan…" : "Tambah email"}
        </Button>
        {full ? <p className="text-xs text-muted">Daftar sudah penuh ({maks} email).</p> : null}
      </form>
    </div>
  );
}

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
      <InvitedEmails planId={planId} />
    </Card>
  );
}
