"use client";

import { CartesianGrid, Line, LineChart, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { Card, CardHeader } from "@/components/ui/card";
import { AXIS_TICK, CHART_GLOW_CLASS, CapsuleCursor, GRID_STROKE, useReducedMotion } from "@/components/ui/chart-kit";
import type { ScenarioResult } from "@/lib/api/simulation";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";
import { ScenarioSwatch, scenarioStyle } from "./scenario-style";

const STEP = 5_000_000;

/** The figures are balances, so say so: a scenario is often named after a lender and its name alone reads like that lender's bill. */
export function SaldoTooltip({ bulan, rows, compare }: { bulan: string; rows: { index: number; name: string; saldo: number }[]; compare: boolean }) {
  return (
    <div className="space-y-1.5 rounded-2xl bg-tooltip px-4 py-3 text-xs text-tooltip-fg shadow-xl">
      <p className="font-medium text-tooltip-fg/70">{compare ? `Saldo ${formatMonth(bulan)}` : formatMonth(bulan)}</p>
      {rows.map((r) => (
        <p key={r.index} className="flex justify-between gap-6 tabular-nums">
          <span className="text-tooltip-fg/70">{compare ? r.name : "Saldo"}</span>
          <span className="font-semibold">{formatRupiah(r.saldo)}</span>
        </p>
      ))}
    </div>
  );
}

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
    <Card aria-labelledby="sim-chart-title" index={1}>
      <CardHeader title="Saldo per bulan" titleId="sim-chart-title" description="Garis merah putus-putus adalah saldo nol, titik-titik kuning adalah buffer. Skenario yang aman selalu di atas keduanya." />
      <ul className="mb-4 flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted">
        {results.map((_, i) => (
          <li key={i} className="flex items-center gap-2">
            <ScenarioSwatch index={i} />
            {names[i]}
          </li>
        ))}
      </ul>
      <div role="img" aria-label="Grafik saldo per bulan untuk setiap skenario" className={`${CHART_GLOW_CLASS} h-72 w-full`}>
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
            <CartesianGrid vertical={false} stroke={GRID_STROKE} />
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
              cursor={<CapsuleCursor />}
              content={({ active, payload }) => {
                const p = active ? (payload?.[0]?.payload as Record<string, string | number | undefined> | undefined) : undefined;
                if (!p) return null;
                const rows = results.flatMap((_, i) => {
                  const saldo = p[`s${i}`];
                  return typeof saldo === "number" ? [{ index: i, name: names[i], saldo }] : [];
                });
                return <SaldoTooltip bulan={String(p.bulan)} rows={rows} compare={results.length > 1} />;
              }}
            />
            {results.map((_, i) => (
              <Line
                key={i}
                type="monotone"
                dataKey={`s${i}`}
                name={`s${i}`}
                stroke={scenarioStyle(i).stroke}
                strokeDasharray={scenarioStyle(i).dash}
                strokeWidth={2.5}
                dot={false}
                isAnimationActive={!reduced}
                animationDuration={500}
              />
            ))}
          </LineChart>
        </ResponsiveContainer>
      </div>
    </Card>
  );
}
