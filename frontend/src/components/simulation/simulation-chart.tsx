"use client";

import { CartesianGrid, Line, LineChart, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { Card, CardHeader } from "@/components/ui/card";
import { AXIS_TICK, CHART_GLOW_CLASS, CapsuleCursor, GRID_STROKE, useReducedMotion } from "@/components/ui/chart-kit";
import type { ScenarioResult } from "@/lib/api/simulation";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";

const STEP = 5_000_000;

export function SaldoTooltip({ bulan, saldo }: { bulan: string; saldo: number }) {
  return (
    <div className="space-y-1.5 rounded-2xl bg-tooltip px-4 py-3 text-xs text-tooltip-fg shadow-xl">
      <p className="font-medium text-tooltip-fg/70">{formatMonth(bulan)}</p>
      <p className="flex justify-between gap-6 tabular-nums">
        <span className="text-tooltip-fg/70">Saldo</span>
        <span className="font-semibold">{formatRupiah(saldo)}</span>
      </p>
    </div>
  );
}

export default function SimulationChart({ result, name, buffer }: { result: ScenarioResult; name: string; buffer: number }) {
  const reduced = useReducedMotion();
  const data = result.months.map((m) => ({ bulan: m.bulan, saldo: m.saldo, label: `${monthLabelShort(m.bulan)} ${m.bulan.slice(2, 4)}` }));

  return (
    <Card aria-labelledby="sim-chart-title" index={1}>
      <CardHeader title="Saldo per bulan" titleId="sim-chart-title" description="Garis merah putus-putus adalah saldo nol, titik-titik kuning adalah buffer. Saldo yang aman selalu di atas keduanya." />
      <div role="img" aria-label={`Grafik saldo per bulan ${name}`} className={`${CHART_GLOW_CLASS} h-72 w-full`}>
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
                const p = active ? (payload?.[0]?.payload as (typeof data)[number] | undefined) : undefined;
                return p ? <SaldoTooltip bulan={p.bulan} saldo={p.saldo} /> : null;
              }}
            />
            <Line type="monotone" dataKey="saldo" name="Saldo" stroke="var(--chart-1)" strokeWidth={2.5} dot={false} isAnimationActive={!reduced} animationDuration={500} />
          </LineChart>
        </ResponsiveContainer>
      </div>
    </Card>
  );
}
