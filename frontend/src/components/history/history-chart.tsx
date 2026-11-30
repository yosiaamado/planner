"use client";

import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { AXIS_TICK, useReducedMotion } from "@/components/summary/chart-utils";
import type { HistoryMonth } from "@/lib/api/history";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";

export default function HistoryChart({ months }: { months: HistoryMonth[] }) {
  const reduced = useReducedMotion();
  const data = months.map((m) => ({ bulan: m.bulan, label: `${monthLabelShort(m.bulan)} ${m.bulan.slice(2, 4)}`, total: m.totalCicilan }));
  return (
    <section aria-labelledby="hist-chart-title" className="rounded-2xl border border-border bg-surface p-5">
      <h2 id="hist-chart-title" className="text-base font-semibold">
        Total cicilan per bulan
      </h2>
      <p className="text-sm text-muted">
        {formatMonth(months[0].bulan)} sampai {formatMonth(months[months.length - 1].bulan)}
      </p>
      <div role="img" aria-label="Grafik batang total cicilan tiap bulan dari data lama" className="mt-4 h-64 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
            <CartesianGrid vertical={false} stroke="var(--border)" />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval="preserveStartEnd" minTickGap={24} tick={AXIS_TICK} />
            <YAxis width={64} tickLine={false} axisLine={false} domain={[0, (max: number) => Math.ceil(max / 2_000_000) * 2_000_000]} tickFormatter={(v: number) => formatRupiahShort(v)} tick={AXIS_TICK} />
            <Tooltip
              cursor={{ fill: "var(--surface-2)" }}
              content={({ active, payload }) => {
                const p = active ? (payload?.[0]?.payload as (typeof data)[number] | undefined) : undefined;
                if (!p) return null;
                return (
                  <div className="rounded-lg border border-border bg-surface px-3 py-2 text-sm shadow-md">
                    <p className="text-xs text-muted">{formatMonth(p.bulan)}</p>
                    <p className="font-semibold tabular-nums">{formatRupiah(p.total)}</p>
                  </div>
                );
              }}
            />
            <Bar dataKey="total" fill="var(--accent)" radius={[3, 3, 0, 0]} isAnimationActive={!reduced} animationDuration={500} />
          </BarChart>
        </ResponsiveContainer>
      </div>
    </section>
  );
}
