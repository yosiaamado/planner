import { Card, CardHeader } from "@/components/ui/card";
import { HeatCell } from "@/components/ui/chart-kit";
import type { DailyOverview } from "@/lib/api/daily";
import { formatRupiah } from "@/lib/format";
import { MONTH_NAMES_ID, WEEKDAYS_ID, weekdayMondayFirst } from "@/lib/month";
import { cn } from "@/lib/utils";

type Level = 0 | 1 | 2 | 3 | 4;

export function heatLevel(expense: number, max: number): Level {
  if (expense <= 0 || max <= 0) return 0;
  return Math.max(1, Math.min(4, Math.ceil((expense / max) * 4))) as Level;
}

export function SpendHeatmap({ overview }: { overview: DailyOverview }) {
  const max = Math.max(0, ...overview.perDay.map((d) => d.expense));
  const lead = weekdayMondayFirst(overview.perDay[0]?.tanggal ?? `${overview.bulan}-01`);
  const monthName = MONTH_NAMES_ID[Number(overview.bulan.slice(5)) - 1];

  return (
    <Card aria-labelledby="daily-heat-title" index={3}>
      <CardHeader title="Kalender pengeluaran" titleId="daily-heat-title" eyebrow="Makin gelap, makin besar" />
      <div aria-hidden className="mb-1.5 grid grid-cols-7 gap-1.5 text-center text-xs font-medium text-muted">
        {WEEKDAYS_ID.map((d) => (
          <span key={d}>{d}</span>
        ))}
      </div>
      <ul aria-label={`Pengeluaran harian ${monthName}`} className="grid grid-cols-7 gap-1.5">
        {Array.from({ length: lead }, (_, i) => (
          <li key={`pad-${i}`} aria-hidden />
        ))}
        {overview.perDay.map((d) => {
          const day = Number(d.tanggal.slice(8));
          const dayMonth = MONTH_NAMES_ID[Number(d.tanggal.slice(5, 7)) - 1];
          // Future-dated spend (a planned or prepaid entry) still counts toward `max`, so it must be visible too.
          const future = d.tanggal > overview.today && d.expense <= 0;
          const level = future ? null : heatLevel(d.expense, max);
          return (
            <li
              key={d.tanggal}
              aria-label={`${day} ${dayMonth}: ${future ? "belum terjadi" : d.expense > 0 ? formatRupiah(d.expense) : "tidak ada pengeluaran"}`}
              className="relative"
            >
              <HeatCell level={level} className={cn("rounded-xl", d.tanggal === overview.today && "ring-2 ring-accent ring-offset-2 ring-offset-surface")} />
              <span aria-hidden className={cn("absolute inset-0 flex items-center justify-center text-xs font-medium tabular-nums", level !== null && level >= 3 ? "text-white" : "text-text")}>
                {day}
              </span>
            </li>
          );
        })}
      </ul>
      <div aria-hidden className="mt-3 flex items-center justify-end gap-1.5 text-xs text-muted">
        Sedikit
        {([0, 1, 2, 3, 4] as const).map((l) => (
          <HeatCell key={l} level={l} className="size-4 rounded-md" />
        ))}
        Banyak
      </div>
    </Card>
  );
}
