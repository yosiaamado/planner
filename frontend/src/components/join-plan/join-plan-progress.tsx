import { Badge } from "@/components/ui/badge";
import { formatRupiah } from "@/lib/format";
import { formatDateShort } from "@/lib/month";
import type { JoinPlanSummary } from "@/lib/api/join-plans";

export function PlanIdentity({ plan }: { plan: Pick<JoinPlanSummary, "emoji" | "warna" | "nama"> }) {
  return (
    <span
      aria-hidden
      className="flex size-12 shrink-0 items-center justify-center rounded-2xl bg-surface-2 text-2xl"
      style={plan.warna ? { boxShadow: `inset 0 0 0 2px ${plan.warna}` } : undefined}
    >
      {plan.emoji ?? "🎯"}
    </span>
  );
}

export function ProgressBar({ persen, warna, label }: { persen: number; warna: string | null; label: string }) {
  const width = Math.min(100, Math.max(0, persen));
  return (
    <div role="progressbar" aria-label={label} aria-valuemin={0} aria-valuemax={100} aria-valuenow={width} aria-valuetext={`${persen}%`} className="h-2.5 w-full overflow-hidden rounded-full bg-surface-3">
      <div className="h-full rounded-full bg-accent transition-[width] duration-300" style={{ width: `${width}%`, ...(warna ? { backgroundColor: warna } : {}) }} />
    </div>
  );
}

export function JoinPlanProgress({ plan }: { plan: JoinPlanSummary }) {
  return (
    <div className="space-y-4">
      <div className="flex items-end justify-between gap-3">
        <p className="text-4xl font-light tracking-tight tabular-nums">{plan.persen}%</p>
        {plan.tercapai ? <Badge tone="success">Tercapai</Badge> : null}
      </div>
      <ProgressBar persen={plan.persen} warna={plan.warna} label={`Progres ${plan.nama}`} />
      <dl className="grid gap-4 sm:grid-cols-3">
        <div>
          <dt className="text-sm text-muted">Terkumpul</dt>
          <dd className="text-lg font-semibold tabular-nums">{formatRupiah(plan.total)}</dd>
        </div>
        <div>
          <dt className="text-sm text-muted">Target</dt>
          <dd className="text-lg font-semibold tabular-nums">{formatRupiah(plan.target)}</dd>
          {plan.targetTanggal ? <p className="text-xs text-muted">sampai {formatDateShort(plan.targetTanggal)}</p> : null}
        </div>
        <div>
          <dt className="text-sm text-muted">Saldo kamu</dt>
          <dd className="text-lg font-semibold tabular-nums">{formatRupiah(plan.saldoSaya)}</dd>
        </div>
      </dl>
    </div>
  );
}
