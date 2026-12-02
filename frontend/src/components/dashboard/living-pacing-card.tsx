import { ArrowRight, TrendingDown, TrendingUp } from "lucide-react";
import Link from "next/link";
import { Badge } from "@/components/ui/badge";
import { Card, CardAction, CardHeader } from "@/components/ui/card";
import { Money } from "@/components/ui/money";
import type { LivingPacing } from "@/lib/api/living-cost";
import { formatRupiah } from "@/lib/format";
import { cn } from "@/lib/utils";
import { dayMonth, periodLabel } from "./living-cost-format";

function Fact({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="min-w-0">
      <dt className="text-xs font-medium text-muted">{label}</dt>
      <dd className="mt-1 truncate text-base font-semibold tabular-nums">{children}</dd>
    </div>
  );
}

function Flow({ label, value, note, strong }: { label: string; value: number; note?: string; strong?: boolean }) {
  return (
    <div className="min-w-0 flex-1">
      <dt className="text-xs text-muted">{label}</dt>
      <dd className={cn("mt-1 text-sm tabular-nums sm:text-base", strong ? "font-semibold" : "font-medium")}>
        <Money value={value} />
      </dd>
      {note ? <dd className="text-xs text-muted">{note}</dd> : null}
    </div>
  );
}

function PacingBody({ p }: { p: LivingPacing }) {
  const total = Math.max(p.rencana, 1);
  const fill = Math.min(100, (p.terpakai / total) * 100);
  const mark = Math.min(100, (p.seharusnya / total) * 100);
  const boros = p.terpakai > p.seharusnya;
  const gap = Math.abs(p.selisih);
  return (
    <div className="space-y-5">
      <div>
        <p className="text-sm font-medium text-muted">Sisa jatah per hari ({p.hariTersisa} hari lagi)</p>
        <div className="mt-2 flex flex-wrap items-center gap-x-3 gap-y-2">
          <p className="text-4xl font-light tracking-tight tabular-nums">{formatRupiah(p.sisaJatahPerHari)}</p>
          {p.dibatasiSaldo ? <Badge tone="warning">Dibatasi saldo tersedia setelah tagihan</Badge> : null}
        </div>
        {p.dibatasiSaldo ? <p className="mt-2 text-xs text-muted tabular-nums">Jatah rencana {formatRupiah(p.sisaJatahPerHariRencana)} per hari</p> : null}
      </div>

      <div>
        <div
          role="progressbar"
          aria-label="Terpakai dibanding rencana"
          aria-valuemin={0}
          aria-valuemax={p.rencana}
          aria-valuenow={Math.min(p.terpakai, p.rencana)}
          aria-valuetext={`Terpakai ${formatRupiah(p.terpakai)} dari rencana ${formatRupiah(p.rencana)}`}
          className="relative h-3 rounded-full bg-surface-3"
        >
          <div className={cn("h-full rounded-full", boros ? "bg-warning" : "bg-accent")} style={{ width: `${fill}%` }} />
          <span aria-hidden className="absolute -top-1 h-5 w-0.5 rounded-full bg-text" style={{ left: `calc(${mark}% - 1px)` }} />
        </div>
        <dl className="mt-3 flex items-start justify-between gap-4">
          <div className="min-w-0">
            <dt className="text-xs text-muted">Terpakai</dt>
            <dd className="mt-0.5 text-sm font-semibold tabular-nums">{formatRupiah(p.terpakai)}</dd>
          </div>
          <div className="min-w-0 text-right">
            <dt className="text-xs text-muted">Seharusnya sampai hari ini</dt>
            <dd className="mt-0.5 text-sm font-semibold tabular-nums">{formatRupiah(p.seharusnya)}</dd>
          </div>
        </dl>
        {gap > 0 ? (
          <Badge tone={boros ? "danger" : "success"} className="mt-3">
            {boros ? <TrendingUp className="size-3.5" aria-hidden /> : <TrendingDown className="size-3.5" aria-hidden />}
            {boros ? "Lebih" : "Hemat"} {formatRupiah(gap)} dari jatah
          </Badge>
        ) : null}
      </div>

      <dl className="grid grid-cols-2 gap-4 border-t border-border pt-4">
        <Fact label="Jatah per hari">{formatRupiah(p.jatahPerHari)}</Fact>
        <Fact label="Jatah per minggu">{formatRupiah(p.jatahPerMinggu)}</Fact>
      </dl>

      <dl className="flex items-start gap-2 border-t border-border pt-4">
        <Flow label="Saldo sekarang" value={p.saldoSekarang} />
        <ArrowRight className="mt-5 size-4 shrink-0 text-muted" aria-hidden />
        <Flow label="Saldo tersedia" value={p.saldoTersedia} />
        <ArrowRight className="mt-5 size-4 shrink-0 text-muted" aria-hidden />
        <Flow label="Perkiraan saldo akhir periode" value={p.proyeksiAkhirPeriode} note={`per ${dayMonth(p.periodeSelesai)}`} strong />
      </dl>
    </div>
  );
}

export function LivingPacingCard({ pacing, index }: { pacing: LivingPacing | null; index: number }) {
  return (
    <Card index={index} aria-labelledby="pacing-title" className="lg:col-span-7">
      <CardHeader
        title="Biaya hidup"
        titleId="pacing-title"
        eyebrow={pacing ? `Periode ${periodLabel(pacing.periodeMulai, pacing.periodeSelesai)}` : undefined}
        action={<CardAction href="/daily" label="Buka Daily Budget" />}
      />
      {!pacing ? (
        <p className="py-6 text-center text-sm text-muted">
          Atur platform Daily Budget di{" "}
          <Link href="/pengaturan" className="font-medium text-accent-text underline underline-offset-2">
            Pengaturan
          </Link>{" "}
          untuk melihat pacing.
        </p>
      ) : pacing.rencana === 0 ? (
        <p className="py-6 text-center text-sm text-muted">Belum ada rencana biaya hidup bulan ini.</p>
      ) : (
        <PacingBody p={pacing} />
      )}
    </Card>
  );
}
