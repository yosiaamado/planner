import { Card, CardAction, CardHeader } from "@/components/ui/card";
import { Gauge } from "@/components/ui/chart-kit";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatMonth } from "@/lib/month";

export function BillsGaugeCard({ d, index }: { d: Dashboard; index: number }) {
  const { total, lunas } = d.tagihan;
  const pct = total > 0 ? Math.round((lunas / total) * 100) : 0;
  return (
    <Card index={index} aria-labelledby="gauge-title" className="lg:col-span-4">
      <CardHeader title="Progres tagihan" titleId="gauge-title" eyebrow={formatMonth(d.currentMonth)} action={<CardAction href="/catat" label="Buka catatan transaksi" />} />
      <div role="progressbar" aria-label="Tagihan lunas" aria-valuemin={0} aria-valuemax={total} aria-valuenow={lunas} aria-valuetext={`${lunas} dari ${total} lunas`}>
        <Gauge value={lunas} max={total}>
          <span className="text-4xl font-light tracking-tight tabular-nums">{pct}%</span>
          <span className="mt-0.5 text-sm text-muted">
            {lunas} dari {total} lunas
          </span>
        </Gauge>
      </div>
    </Card>
  );
}
