"use client";

import { ArrowLeft, Pencil, Plus, RefreshCw } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import { ApiError, describeError } from "@/lib/api/errors";
import { useDeleteJoinPlan, useJoinPlan, useLeaveJoinPlan, type JoinPlanDetail } from "@/lib/api/join-plans";
import { formatRupiah } from "@/lib/format";
import { JoinPlanEditInline } from "./join-plan-edit-inline";
import { JoinPlanEntryInline } from "./join-plan-entry-inline";
import { JoinPlanHistory } from "./join-plan-history";
import { JoinPlanInvite } from "./join-plan-invite";
import { JoinPlanMembers } from "./join-plan-members";
import { JoinPlanProgress, PlanIdentity } from "./join-plan-progress";

export function JoinPlanDetailView({ id }: { id: string }) {
  const q = useJoinPlan(id);

  if (q.isPending) {
    return (
      <div aria-busy="true" aria-label="Memuat Join Plan" className="space-y-3">
        <Skeleton className="h-10 w-2/3 rounded-xl" />
        <Skeleton className="h-48 rounded-3xl" />
        <Skeleton className="h-40 rounded-3xl" />
      </div>
    );
  }
  if (q.isError) {
    const gone = q.error instanceof ApiError && q.error.status === 404;
    return (
      <StatePanel kind={gone ? "empty" : "error"} title={gone ? "Join Plan tidak ditemukan" : "Join Plan belum bisa dimuat"} description={gone ? "Join Plan ini sudah tidak ada atau kamu bukan anggotanya." : describeError(q.error)}>
        {gone ? (
          <Link href="/join-plan" className="inline-flex min-h-11 items-center rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg">
            Ke Join Plan
          </Link>
        ) : (
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        )}
      </StatePanel>
    );
  }
  return <Loaded plan={q.data} />;
}

function Loaded({ plan }: { plan: JoinPlanDetail }) {
  const owner = plan.peranSaya === "pemilik";
  const [editing, setEditing] = useState(false);
  const [adding, setAdding] = useState(false);
  const tileRef = useRef<HTMLButtonElement>(null);
  const wasAdding = useRef(false);
  useEffect(() => {
    if (wasAdding.current && !adding) tileRef.current?.focus();
    wasAdding.current = adding;
  }, [adding]);

  return (
    <div className="space-y-4 lg:space-y-6">
      <Link href="/join-plan" className="inline-flex min-h-11 items-center gap-1.5 px-1 text-sm font-medium text-muted hover:text-text">
        <ArrowLeft className="size-4" aria-hidden />
        Semua Join Plan
      </Link>
      <PageHeader
        title={plan.nama}
        description={owner ? "Kamu pemilik Join Plan ini." : "Kamu anggota Join Plan ini."}
        actions={
          owner && !editing ? (
            <Button variant="secondary" onClick={() => setEditing(true)}>
              <Pencil className="size-4" aria-hidden />
              Ubah
            </Button>
          ) : undefined
        }
      />
      {editing ? (
        <JoinPlanEditInline plan={plan} onDone={() => setEditing(false)} onCancel={() => setEditing(false)} />
      ) : (
        <Card index={0} className="space-y-5">
          <div className="flex items-center gap-3">
            <PlanIdentity plan={plan} />
            <p className="min-w-0 flex-1 text-sm text-muted">Tujuan bersama · {plan.jumlahAnggota} anggota aktif</p>
          </div>
          <JoinPlanProgress plan={plan} />
        </Card>
      )}
      {adding ? (
        <JoinPlanEntryInline planId={plan.id} onDone={() => setAdding(false)} onCancel={() => setAdding(false)} />
      ) : (
        <button
          ref={tileRef}
          type="button"
          onClick={() => setAdding(true)}
          className="flex min-h-20 w-full items-center justify-center gap-2 rounded-2xl border-2 border-dashed border-border-strong text-sm font-semibold text-muted transition-colors hover:border-accent hover:bg-accent-soft hover:text-accent-text"
        >
          <Plus className="size-5" aria-hidden />
          Setor / Tarik
        </button>
      )}
      {owner ? <JoinPlanInvite planId={plan.id} nama={plan.nama} /> : null}
      <JoinPlanMembers plan={plan} />
      <JoinPlanHistory planId={plan.id} entries={plan.riwayat} />
      <ExitZone plan={plan} owner={owner} />
    </div>
  );
}

function ExitZone({ plan, owner }: { plan: JoinPlanDetail; owner: boolean }) {
  const router = useRouter();
  const del = useDeleteJoinPlan(plan.id);
  const leave = useLeaveJoinPlan(plan.id);
  const [confirming, setConfirming] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const pending = del.isPending || leave.isPending;
  const label = owner ? "Hapus Join Plan" : "Keluar dari Join Plan";

  function run() {
    setError(null);
    const onError = (e: unknown) => setError(describeError(e));
    if (owner) {
      del.mutate(undefined, {
        onSuccess: () => {
          toast.success("Join Plan dihapus");
          router.replace("/join-plan");
        },
        onError,
      });
    } else {
      leave.mutate(undefined, {
        onSuccess: (r) => {
          toast.success(`Kamu keluar. ${formatRupiah(r.dikembalikan)} dikembalikan ke saldo utama.`);
          router.replace("/join-plan");
        },
        onError,
      });
    }
  }

  if (!confirming) {
    return (
      <Button variant="ghost" className="w-full text-danger hover:text-danger" onClick={() => setConfirming(true)}>
        {label}
      </Button>
    );
  }
  return (
    <div role="group" aria-label={label} className="space-y-3 rounded-2xl border border-border bg-surface p-5 shadow-card">
      <p className="text-sm">
        {owner
          ? "Hapus Join Plan ini? Saldo setiap anggota dikembalikan ke saldo utama masing-masing."
          : `Keluar dari Join Plan ini? Saldo kamu ${formatRupiah(plan.saldoSaya)} dikembalikan ke saldo utama.`}
      </p>
      {error ? (
        <p role="alert" className="text-sm font-medium text-danger">
          {error}
        </p>
      ) : null}
      <div className="flex gap-3">
        <Button variant="secondary" className="flex-1" disabled={pending} onClick={() => setConfirming(false)}>
          Batal
        </Button>
        <Button variant="danger" className="flex-1" disabled={pending} onClick={run}>
          {pending ? "Memproses…" : owner ? "Hapus" : "Keluar"}
        </Button>
      </div>
    </div>
  );
}
