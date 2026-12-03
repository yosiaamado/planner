"use client";

import { RefreshCw } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Field, Input } from "@/components/ui/field";
import { PageHeader } from "@/components/ui/page-header";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import { useMe } from "@/lib/api/auth";
import { ApiError, describeError } from "@/lib/api/errors";
import { useGabungPreview, useJoinByCode } from "@/lib/api/gabung";

const INVALID = "Kode undangan tidak valid, sudah tidak berlaku, atau email akunmu belum diundang.";
const HEX = /^#[0-9A-Fa-f]{6}$/;
const linkClass = "inline-flex min-h-11 items-center justify-center rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg hover:brightness-110";

export function GabungView({ kode }: { kode: string }) {
  const router = useRouter();
  const preview = useGabungPreview(kode);
  const me = useMe();
  const join = useJoinByCode(kode);
  const [nama, setNama] = useState("");

  const joinError = join.error instanceof ApiError ? join.error : null;
  const nameError = joinError?.errors?.namaTampilan?.[0];
  const needName = (!!me.data && !me.data.user.name.trim()) || !!nameError;

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (join.isPending) return;
    join.mutate(
      { namaTampilan: needName ? nama.trim() : null },
      { onSuccess: (res) => router.push(`/join-plan/${res.joinPlanId}`) },
    );
  }

  const err = preview.error;
  const notFound = err instanceof ApiError && err.status === 404;
  const rateLimited = err instanceof ApiError && err.status === 429;

  return (
    <div className="mx-auto w-full max-w-lg space-y-4 lg:space-y-6">
      <PageHeader title="Gabung Join Plan" />
      {preview.isPending ? (
        <div aria-busy="true" aria-label="Memeriksa kode undangan">
          <Skeleton className="h-64 rounded-3xl" />
        </div>
      ) : notFound ? (
        <StatePanel kind="error" title={INVALID}>
          <Link href="/join-plan" className={linkClass}>Ke Join Plan</Link>
        </StatePanel>
      ) : preview.isError ? (
        <StatePanel kind="error" title="Undangan belum bisa dimuat" description={describeError(err)}>
          {rateLimited ? null : (
            <Button onClick={() => void preview.refetch()}>
              <RefreshCw className="size-4" aria-hidden />
              Coba lagi
            </Button>
          )}
        </StatePanel>
      ) : (
        <Card index={0} className="space-y-5 text-center">
          <div className="flex flex-col items-center gap-3">
            <p className="text-sm text-muted">{preview.data.pengundang} mengajak kamu bergabung ke</p>
            <span
              aria-hidden
              className="flex size-16 items-center justify-center rounded-2xl bg-accent-soft text-3xl"
              style={preview.data.warna && HEX.test(preview.data.warna) ? { backgroundColor: `${preview.data.warna}26` } : undefined}
            >
              {preview.data.emoji ?? "🎯"}
            </span>
            <p className="max-w-full break-words text-xl font-semibold">{preview.data.nama}</p>
          </div>
          {preview.data.sudahBergabung ? (
            <div className="flex flex-col items-center gap-3">
              <p className="text-sm font-medium">Kamu sudah bergabung.</p>
              <Link href={preview.data.joinPlanId ? `/join-plan/${preview.data.joinPlanId}` : "/join-plan"} className={linkClass}>
                Buka Join Plan
              </Link>
            </div>
          ) : (
            <form onSubmit={onSubmit} noValidate className="space-y-4 text-left" aria-label="Gabung Join Plan">
              {join.error && !nameError ? (
                <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
                  {describeError(join.error)}
                </div>
              ) : null}
              {needName ? (
                <Field label="Nama tampilan" hint="Nama ini terlihat oleh anggota lain." error={nameError}>
                  {(p) => <Input {...p} type="text" name="namaTampilan" autoComplete="name" maxLength={100} value={nama} onChange={(e) => setNama(e.target.value)} />}
                </Field>
              ) : null}
              <Button type="submit" className="w-full" disabled={join.isPending || (needName && !nama.trim())}>
                {join.isPending ? "Memproses…" : "Gabung"}
              </Button>
            </form>
          )}
        </Card>
      )}
    </div>
  );
}
