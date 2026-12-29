"use client";

import { useState } from "react";
import { Bar, BarChart, CartesianGrid, Cell, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { Card, CardHeader } from "@/components/ui/card";
import { AXIS_TICK, Donut, GRID_STROKE, PillTooltip, SERIES_OTHER, useReducedMotion } from "@/components/ui/chart-kit";
import type { DailyOverview } from "@/lib/api/daily";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatDateShort } from "@/lib/month";
import { CategoryIcon } from "./category-icon";

type Point = { tanggal: string; label: string; expense: number };

const MIN_TICK_STEP = 10_000;
const STEP_MULTIPLIERS = [1, 2, 2.5, 5, 10];

export function niceDailyAxis(max: number): { top: number; ticks: number[] } {
  const base = Math.max(MIN_TICK_STEP, max > 0 ? 10 ** Math.floor(Math.log10(max / 4)) : 0);
  const step = STEP_MULTIPLIERS.map((m) => m * base).find((s) => Math.ceil(max / s) <= 4) ?? base * 10;
  const top = Math.max(step, Math.ceil(max / step) * step);
  return { top, ticks: Array.from({ length: Math.round(top / step) + 1 }, (_, i) => i * step) };
}

export function SpendBars({ overview }: { overview: DailyOverview }) {
  const reduced = useReducedMotion();
  const [hover, setHover] = useState<string | null>(null);
  const running = overview.perDay.some((d) => d.tanggal === overview.today);
  const data: Point[] = overview.perDay.map((d) => ({ tanggal: d.tanggal, label: String(Number(d.tanggal.slice(8))), expense: d.expense }));
  const withSpend = data.filter((d) => d.expense > 0);
  const peak = withSpend.reduce<Point | null>((m, p) => (!m || p.expense > m.expense ? p : m), null);
  const spotlight = hover ?? (running ? overview.today : peak?.tanggal ?? null);
  const elapsed = Math.min(overview.daysInMonth, overview.perDay.filter((d) => d.tanggal <= overview.today).length);
  const spentSoFar = overview.perDay.reduce((sum, d) => (d.tanggal <= overview.today ? sum + d.expense : sum), 0);
  const average = elapsed > 0 ? Math.round(spentSoFar / elapsed) : 0;
  const axis = niceDailyAxis(Math.max(0, ...data.map((d) => d.expense)));

  return (
    <Card aria-labelledby="daily-bars-title" index={1}>
      <CardHeader
        title="Pengeluaran per hari"
        titleId="daily-bars-title"
        eyebrow={average > 0 ? `Rata-rata ${formatRupiah(average)} per hari berjalan` : "Belum ada pengeluaran bulan ini"}
      />
      <div role="img" aria-label="Grafik batang pengeluaran harian. Rincian per hari ada di daftar setelah grafik." className="h-56 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} margin={{ top: 8, right: 4, bottom: 0, left: 0 }} barCategoryGap="18%" onMouseLeave={() => setHover(null)}>
            <CartesianGrid vertical={false} stroke={GRID_STROKE} />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval="preserveStartEnd" minTickGap={16} tick={AXIS_TICK} />
            <YAxis width={52} tickLine={false} axisLine={false} domain={[0, axis.top]} ticks={axis.ticks} tickFormatter={(v: number) => formatRupiahShort(v)} tick={AXIS_TICK} />
            <Tooltip
              cursor={{ fill: "var(--accent)", fillOpacity: 0.08, radius: 8 }}
              content={
                <PillTooltip<Point>
                  render={(p) => (
                    <>
                      <span className="text-tooltip-fg/70">{formatDateShort(p.tanggal)}</span>
                      <span className="font-semibold tabular-nums">{formatRupiah(p.expense)}</span>
                    </>
                  )}
                />
              }
            />
            <Bar dataKey="expense" fill="var(--chart-1)" radius={[5, 5, 0, 0]} isAnimationActive={!reduced} animationDuration={600} onMouseEnter={(_, i) => setHover(data[i]?.tanggal ?? null)}>
              {data.map((d) => (
                <Cell key={d.tanggal} fillOpacity={d.tanggal === spotlight ? 1 : 0.35} />
              ))}
            </Bar>
          </BarChart>
        </ResponsiveContainer>
      </div>
      <ul aria-label="Pengeluaran per hari" className="sr-only">
        {withSpend.map((d) => (
          <li key={d.tanggal}>
            {formatDateShort(d.tanggal)}: {formatRupiah(d.expense)}
          </li>
        ))}
      </ul>
    </Card>
  );
}

export function CategoryDonut({ overview }: { overview: DailyOverview }) {
  const rows = overview.perCategory.filter((c) => c.spent > 0);
  const total = rows.reduce((s, c) => s + c.spent, 0);
  return (
    <Card aria-labelledby="daily-donut-title" index={2}>
      <CardHeader title="Per kategori" titleId="daily-donut-title" eyebrow="Porsi pengeluaran bulan ini" />
      {rows.length === 0 ? (
        <p className="py-6 text-center text-sm text-muted">Belum ada pengeluaran untuk dipecah per kategori.</p>
      ) : (
        <div className="flex flex-col items-center gap-5 sm:flex-row sm:items-center">
          <Donut data={rows.map((c) => ({ key: c.categoryId ?? "none", value: c.spent, color: c.categoryId ? c.warna : SERIES_OTHER }))} size={168}>
            <span className="text-xs text-muted">Total</span>
            <span className="text-base font-semibold tabular-nums">{formatRupiah(total)}</span>
          </Donut>
          <ul aria-label="Pengeluaran per kategori" className="w-full min-w-0 flex-1 space-y-2">
            {rows.map((c) => (
              <li key={c.categoryId ?? "none"} className="flex items-center gap-2.5">
                <CategoryIcon icon={c.icon} warna={c.warna} className="size-8 [&_svg]:size-4" />
                <span className="min-w-0 flex-1 truncate text-sm font-medium">{c.name}</span>
                <span className="text-sm tabular-nums">{formatRupiah(c.spent)}</span>
                <span className="w-10 text-right text-xs tabular-nums text-muted">{Math.round((c.spent / total) * 100)}%</span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </Card>
  );
}
