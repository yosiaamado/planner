import { Card, CardAction } from "@/components/ui/card";
import { Stat } from "@/components/ui/stat";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatRupiah } from "@/lib/format";
import { formatDateShort } from "@/lib/month";
import { statusOf } from "./month-status";

function PlanSplit({ items }: { items: { label: string; value: number }[] }) {
  return (
    <dl className="mt-5 grid grid-cols-2 gap-4 border-t border-border pt-4">
      {items.map((i) => (
        <div key={i.label}>
          <dt className="text-xs text-muted">{i.label}</dt>
          <dd className="mt-0.5 text-sm font-medium tabular-nums">{formatRupiah(i.value)}</dd>
        </div>
      ))}
    </dl>
  );
}

function pctOf(real: number, plan: number) {
  return plan > 0 ? Math.round((real / plan) * 100) : null;
}

export function BalanceCard({ d, index }: { d: Dashboard; index: number }) {
  const status = statusOf(d.saldoSekarang, d.bufferMinimum);
  const delta =
    status === "minus"
      ? { label: "MINUS", tone: "danger" as const, trend: "down" as const }
      : status === "di_bawah_buffer"
        ? { label: "Di bawah buffer", tone: "warning" as const }
        : { label: "Aman", tone: "success" as const, trend: "up" as const };

  return (
    <Card index={index} className="lg:col-span-4">
      <div className="absolute right-5 top-5 sm:right-6 sm:top-6">
        <CardAction href="/summary" label="Lihat summary bulanan" />
      </div>
      <Stat
        label="Saldo utama"
        amount={d.saldoSekarang}
        format={formatRupiah}
        negative={d.saldoSekarang < 0}
        delta={delta}
        caption={`Posisi kas per ${formatDateShort(d.today)}`}
      />
      <dl className="mt-5 grid grid-cols-2 gap-4 border-t border-border pt-4">
        <div>
          <dt className="text-xs text-muted">Sisa rencana bulan ini</dt>
          <dd className="mt-0.5 text-sm font-medium tabular-nums">{formatRupiah(d.bulanIni.rencana.sisa)}</dd>
        </div>
        <div>
          <dt className="text-xs text-muted">Ruang aman bulan ini</dt>
          <dd className="mt-0.5 text-sm font-medium tabular-nums">{formatRupiah(d.tabunganAman.bulanIni)}</dd>
        </div>
        <div>
          <dt className="text-xs text-muted">Tabungan</dt>
          <dd className="mt-0.5 text-sm font-medium tabular-nums">{formatRupiah(d.tabungan.saldoTabungan)}</dd>
        </div>
        {d.tabungan.saldoJoinPlan ? (
          <div>
            <dt className="text-xs text-muted">Join Plan</dt>
            <dd className="mt-0.5 text-sm font-medium tabular-nums">{formatRupiah(d.tabungan.saldoJoinPlan)}</dd>
          </div>
        ) : null}
        <div>
          <dt className="text-xs text-muted">Total aset</dt>
          <dd className="mt-0.5 text-sm font-semibold tabular-nums">{formatRupiah(d.tabungan.totalAset)}</dd>
        </div>
      </dl>
    </Card>
  );
}

export function IncomeCard({ d, index }: { d: Dashboard; index: number }) {
  const plan = d.bulanIni.rencana.masuk;
  const real = d.bulanIni.realisasi.masuk;
  const pct = pctOf(real, plan);
  return (
    <Card index={index} className="lg:col-span-4">
      <div className="absolute right-5 top-5 sm:right-6 sm:top-6">
        <CardAction href="/catat" label="Lihat transaksi masuk" />
      </div>
      <Stat
        label="Masuk bulan ini"
        amount={real}
        format={formatRupiah}
        delta={pct === null ? undefined : { label: `${pct}% dari rencana`, tone: pct >= 100 ? "success" : "neutral", trend: pct >= 100 ? "up" : undefined }}
        caption="Dari transaksi yang sudah dicatat"
      />
      <PlanSplit
        items={[
          { label: "Rencana bulan ini", value: plan },
          { label: "Belum masuk", value: Math.max(plan - real, 0) },
        ]}
      />
    </Card>
  );
}

export function ExpenseCard({ d, index }: { d: Dashboard; index: number }) {
  const plan = d.bulanIni.rencana.keluar;
  const real = d.bulanIni.realisasi.keluar;
  const pct = pctOf(real, plan);
  const over = pct !== null && pct > 100;
  return (
    <Card index={index} className="lg:col-span-4">
      <div className="absolute right-5 top-5 sm:right-6 sm:top-6">
        <CardAction href="/catat" label="Lihat transaksi keluar" />
      </div>
      <Stat
        label="Keluar bulan ini"
        amount={real}
        format={formatRupiah}
        delta={pct === null ? undefined : over ? { label: "Melebihi rencana", tone: "danger", trend: "up" } : { label: `${pct}% dari rencana`, tone: "neutral" }}
        caption="Dari transaksi yang sudah dicatat"
      />
      <PlanSplit
        items={[
          { label: "Rencana bulan ini", value: plan },
          { label: over ? "Lebih dari rencana" : "Sisa anggaran", value: Math.abs(plan - real) },
        ]}
      />
    </Card>
  );
}
