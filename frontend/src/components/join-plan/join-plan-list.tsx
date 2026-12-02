"use client";

import { Plus, RefreshCw } from "lucide-react";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { Badge, type Tone } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import { describeError } from "@/lib/api/errors";
import { useJoinPlans, type JoinPlanRiwayat, type JoinPlanSummary } from "@/lib/api/join-plans";
import { formatRupiah } from "@/lib/format";
import { formatDateShort } from "@/lib/month";
import { JoinPlanCodeField } from "./join-plan-code-field";
import { JoinPlanCreateInline } from "./join-plan-create-inline";
import { PlanIdentity, ProgressBar } from "./join-plan-progress";

const ENDED: Record<JoinPlanRiwayat["status"], { label: string; tone: Tone }> = {
  keluar: { label: "Keluar", tone: "neutral" },
  dikeluarkan: { label: "Dikeluarkan", tone: "warning" },
  rencana_dihapus: { label: "Dihapus", tone: "neutral" },
};

export function JoinPlanListView() {
  const q = useJoinPlans();
  const [adding, setAdding] = useState(false);
  const tileRef = useRef<HTMLButtonElement>(null);
  const wasAdding = useRef(false);
  useEffect(() => {
    if (wasAdding.current && !adding) tileRef.current?.focus();
    wasAdding.current = adding;
  }, [adding]);

  return (
    <div className="space-y-4 lg:space-y-6">
      <PageHeader title="Join Plan" description="Nabung bareng untuk satu tujuan" />
      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat Join Plan" className="space-y-3">
          <Skeleton className="h-32 rounded-3xl" />
          <Skeleton className="h-32 rounded-3xl" />
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Join Plan belum bisa dimuat" description={describeError(q.error)}>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </StatePanel>
      ) : (
        <>
          {q.data.aktif.length === 0 ? (
            <StatePanel kind="empty" title="Belum ada Join Plan" description="Buat satu untuk menabung bareng teman atau keluarga, atau masukkan kode undangan." />
          ) : (
            <ul className="grid gap-3 md:grid-cols-2">
              {q.data.aktif.map((p) => (
                <li key={p.id} className="min-w-0">
                  <PlanCard plan={p} />
                </li>
              ))}
            </ul>
          )}
          {adding ? (
            <JoinPlanCreateInline onCancel={() => setAdding(false)} />
          ) : (
            <button
              ref={tileRef}
              type="button"
              onClick={() => setAdding(true)}
              className="flex min-h-20 w-full items-center justify-center gap-2 rounded-2xl border-2 border-dashed border-border-strong text-sm font-semibold text-muted transition-colors hover:border-accent hover:bg-accent-soft hover:text-accent-text"
            >
              <Plus className="size-5" aria-hidden />
              Buat Join Plan
            </button>
          )}
          <JoinPlanCodeField />
          {q.data.riwayat.length > 0 ? <Riwayat items={q.data.riwayat} /> : null}
        </>
      )}
    </div>
  );
}

function PlanCard({ plan }: { plan: JoinPlanSummary }) {
  return (
    <Link href={`/join-plan/${plan.id}`} className="block rounded-3xl focus-visible:outline-2">
      <Card as="div" className="space-y-4 transition-colors hover:bg-surface-2">
        <div className="flex items-center gap-3">
          <PlanIdentity plan={plan} />
          <div className="min-w-0 flex-1">
            <p className="truncate text-base font-semibold">{plan.nama}</p>
            <p className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-muted">
              <span>{plan.jumlahAnggota} anggota</span>
              {plan.peranSaya === "pemilik" ? <Badge tone="accent">Pemilik</Badge> : null}
              {plan.tercapai ? <Badge tone="success">Tercapai</Badge> : null}
            </p>
          </div>
          <p className="text-xl font-light tabular-nums">{plan.persen}%</p>
        </div>
        <ProgressBar persen={plan.persen} warna={plan.warna} label={`Progres ${plan.nama}`} />
        <p className="text-sm text-muted tabular-nums">
          {formatRupiah(plan.total)} dari {formatRupiah(plan.target)}
        </p>
      </Card>
    </Link>
  );
}

function Riwayat({ items }: { items: JoinPlanRiwayat[] }) {
  return (
    <section aria-labelledby="jp-riwayat" className="space-y-2">
      <h2 id="jp-riwayat" className="px-1 text-base font-semibold">
        Riwayat
      </h2>
      <ul className="divide-y divide-border overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
        {items.map((r, i) => (
          <li key={`${r.nama}-${r.berakhir}-${i}`} className="flex items-center gap-3 px-4 py-3">
            <span aria-hidden className="text-xl">
              {r.emoji ?? "🎯"}
            </span>
            <div className="min-w-0 flex-1">
              <p className="truncate font-medium">{r.nama}</p>
              <p className="text-xs text-muted tabular-nums">
                {formatDateShort(r.berakhir)} · Setor {formatRupiah(r.totalSetor)} · Tarik {formatRupiah(r.totalTarik)}
              </p>
            </div>
            <Badge tone={ENDED[r.status].tone} className="whitespace-nowrap">
              {ENDED[r.status].label}
            </Badge>
          </li>
        ))}
      </ul>
    </section>
  );
}
