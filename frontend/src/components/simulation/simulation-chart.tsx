"use client";

import { CartesianGrid, Legend, Line, LineChart, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { AXIS_TICK, useReducedMotion } from "@/components/summary/chart-utils";
import type { ScenarioResult } from "@/lib/api/simulation";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";

const STYLES = [
  { stroke: "var(--accent)", dash: undefined },
  { stroke: "var(--text)", dash: "6 3" },
  { stroke: "var(--text-muted)", dash: "2 3" },
  { stroke: "var(--warning)", dash: "10 3 2 3" },
];
const STEP = 5_000_000;

export default function SimulationChart({ results, names, buffer }: { results: ScenarioResult[]; names: string[]; buffer: number }) {
  const reduced = useReducedMotion();
  const months = [...new Set(results.flatMap((r) => r.months.map((m) => m.bulan)))].sort();
  const data = months.map((bulan) => {
    const row: Record<string, string | number | undefined> = { bulan, label: `${monthLabelShort(bulan)} ${bulan.slice(2, 4)}` };
    results.forEach((r, i) => {
      row[`s${i}`] = r.months.find((m) => m.bulan === bulan)?.saldo;
    });
    return row;
  });

  return (
    <section aria-labelledby="sim-chart-title" className="rounded-2xl border border-border bg-surface p-5">
      <h2 id="sim-chart-title" className="text-base font-semibold">
        Saldo per bulan
      </h2>
      <p className="text-sm text-muted">Setiap garis punya pola berbeda supaya tetap terbaca tanpa warna.</p>
      <div role="img" aria-label="Grafik saldo per bulan untuk setiap skenario" className="mt-4 h-72 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
            <CartesianGrid vertical={false} stroke="var(--border)" />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval="preserveStartEnd" minTickGap={16} tick={AXIS_TICK} />
            <YAxis
              width={64}
              tickLine={false}
              axisLine={false}
              tickFormatter={(v: number) => formatRupiahShort(v)}
              domain={[(min: number) => Math.floor(Math.min(min, 0) / STEP) * STEP, (max: number) => Math.ceil(Math.max(max, buffer) / STEP) * STEP]}
              tick={AXIS_TICK}
            />
            <ReferenceLine y={0} stroke="var(--danger)" strokeDasharray="4 4" />
            <ReferenceLine y={buffer} stroke="var(--warning)" strokeDasharray="1 5" />
            <Tooltip
              cursor={{ stroke: "var(--border)" }}
              content={({ active, payload }) => {
                const p = active ? (payload?.[0]?.payload as Record<string, string | number | undefined> | undefined) : undefined;
                if (!p) return null;
                return (
                  <div className="space-y-1 rounded-lg border border-border bg-surface px-3 py-2 text-sm shadow-md">
                    <p className="text-xs text-muted">{formatMonth(String(p.bulan))}</p>
                    {results.map((_, i) => {
                      const v = p[`s${i}`];
                      return typeof v === "number" ? (
                        <p key={i} className="flex justify-between gap-4 tabular-nums">
                          <span className="text-muted">{names[i]}</span>
                          <span className={v < 0 ? "font-semibold text-danger" : "font-semibold"}>{formatRupiah(v)}</span>
                        </p>
                      ) : null;
                    })}
                  </div>
                );
              }}
            />
            <Legend formatter={(v: string) => <span className="text-xs text-muted">{names[Number(v.slice(1))]}</span>} />
            {results.map((_, i) => (
              <Line
                key={i}
                type="monotone"
                dataKey={`s${i}`}
                name={`s${i}`}
                stroke={STYLES[i % STYLES.length].stroke}
                strokeDasharray={STYLES[i % STYLES.length].dash}
                strokeWidth={2.5}
                dot={false}
                isAnimationActive={!reduced}
                animationDuration={500}
              />
            ))}
          </LineChart>
        </ResponsiveContainer>
      </div>
    </section>
  );
}
