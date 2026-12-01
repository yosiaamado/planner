import { Card, CardHeader } from "@/components/ui/card";
import { HeatCell } from "@/components/ui/chart-kit";
import type { HistoryMonth } from "@/lib/api/history";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

const INITIALS = ["J", "F", "M", "A", "M", "J", "J", "A", "S", "O", "N", "D"];
const ROW = "grid grid-cols-[2.5rem_repeat(12,minmax(0,1fr))] items-center gap-1";

function levelOf(total: number, max: number): 0 | 1 | 2 | 3 | 4 {
  if (total <= 0 || max <= 0) return 0;
  const r = total / max;
  return r > 0.75 ? 4 : r > 0.5 ? 3 : r > 0.25 ? 2 : 1;
}

export function HistoryHeatmap({ months, className }: { months: HistoryMonth[]; className?: string }) {
  const byMonth = new Map(months.map((m) => [m.bulan, m.totalCicilan]));
  const max = Math.max(...months.map((m) => m.totalCicilan), 0);
  const years = [...new Set(months.map((m) => m.bulan.slice(0, 4)))].sort().reverse();

  return (
    <Card aria-labelledby="heat-title" index={4} className={className}>
      <CardHeader title="Intensitas cicilan" titleId="heat-title" eyebrow="Makin pekat, makin besar cicilan bulan itu." />
      <div role="img" aria-label="Peta panas total cicilan per bulan, dikelompokkan per tahun. Rinciannya ada di daftar bulan di bawah." className="space-y-1.5">
        <div className={`${ROW} text-[11px] text-muted`} aria-hidden>
          <span />
          {INITIALS.map((c, i) => (
            <span key={i} className="text-center">
              {c}
            </span>
          ))}
        </div>
        {years.map((y) => (
          <div key={y} className={ROW}>
            <span className="text-xs tabular-nums text-muted">{y}</span>
            {INITIALS.map((_, i) => {
              const bulan = `${y}-${String(i + 1).padStart(2, "0")}`;
              const total = byMonth.get(bulan);
              return (
                <HeatCell
                  key={bulan}
                  className="rounded-md"
                  level={total === undefined ? null : levelOf(total, max)}
                  title={total === undefined ? `${formatMonth(bulan)}: tanpa data` : `${formatMonth(bulan)}: ${formatRupiah(total)}`}
                />
              );
            })}
          </div>
        ))}
      </div>
      <div className="mt-4 flex flex-wrap items-center gap-x-4 gap-y-2 text-xs text-muted" aria-hidden>
        <span className="flex items-center gap-1.5">
          Rendah
          {([1, 2, 3, 4] as const).map((l) => (
            <HeatCell key={l} level={l} className="size-4 rounded-md" />
          ))}
          Tinggi
        </span>
        <span className="flex items-center gap-1.5">
          <HeatCell level={null} className="size-4 rounded-md" />
          Tanpa data
        </span>
      </div>
    </Card>
  );
}
