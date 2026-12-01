"use client";

import { useState } from "react";
import { Bar, BarChart, CartesianGrid, Cell, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { Card, CardHeader } from "@/components/ui/card";
import { AXIS_TICK, GRID_STROKE, PillTooltip, useReducedMotion } from "@/components/ui/chart-kit";
import type { HistoryMonth } from "@/lib/api/history";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";

type Point = { bulan: string; label: string; total: number };

export default function HistoryChart({ months, className }: { months: HistoryMonth[]; className?: string }) {
  const reduced = useReducedMotion();
  const [hover, setHover] = useState<string | null>(null);
  const data: Point[] = months.map((m) => ({ bulan: m.bulan, label: `${monthLabelShort(m.bulan)} ${m.bulan.slice(2, 4)}`, total: m.totalCicilan }));
  const peak = data.reduce((m, p) => (p.total > m.total ? p : m), data[0]);
  const spotlight = hover ?? peak.bulan;

  return (
    <Card aria-labelledby="hist-chart-title" index={3} className={className}>
      <CardHeader
        title="Total cicilan per bulan"
        titleId="hist-chart-title"
        eyebrow={`${formatMonth(months[0].bulan)} sampai ${formatMonth(months[months.length - 1].bulan)}. ${formatMonth(spotlight)} disorot.`}
      />
      <div role="img" aria-label="Grafik batang total cicilan tiap bulan dari data lama" className="h-64 w-full lg:h-72">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 0 }} barCategoryGap="24%" onMouseLeave={() => setHover(null)}>
            <CartesianGrid vertical={false} stroke={GRID_STROKE} />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval="preserveStartEnd" minTickGap={24} tick={AXIS_TICK} />
            <YAxis
              width={60}
              tickLine={false}
              axisLine={false}
              domain={[0, (max: number) => Math.ceil(max / 2_000_000) * 2_000_000]}
              tickFormatter={(v: number) => formatRupiahShort(v)}
              tick={AXIS_TICK}
            />
            <Tooltip
              cursor={{ fill: "var(--accent)", fillOpacity: 0.08, radius: 12 }}
              content={
                <PillTooltip<Point>
                  render={(p) => (
                    <>
                      <span className="text-tooltip-fg/70">{formatMonth(p.bulan)}</span>
                      <span className="font-semibold tabular-nums">{formatRupiah(p.total)}</span>
                    </>
                  )}
                />
              }
            />
            <Bar
              dataKey="total"
              fill="var(--chart-1)"
              radius={[6, 6, 0, 0]}
              isAnimationActive={!reduced}
              animationDuration={600}
              onMouseEnter={(_, i) => setHover(data[i]?.bulan ?? null)}
            >
              {data.map((d) => (
                <Cell key={d.bulan} fillOpacity={d.bulan === spotlight ? 1 : 0.35} />
              ))}
            </Bar>
          </BarChart>
        </ResponsiveContainer>
      </div>
    </Card>
  );
}
