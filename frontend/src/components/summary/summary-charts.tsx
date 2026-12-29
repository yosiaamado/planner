"use client";

import { useState } from "react";
import { Area, AreaChart, Bar, BarChart, CartesianGrid, Cell, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { monthStatusLabel } from "@/components/ui/badge";
import { Card, CardHeader } from "@/components/ui/card";
import { AXIS_TICK, AreaGradient, CHART_GLOW_CLASS, CapsuleCursor, GRID_STROKE, PillTooltip, useReducedMotion } from "@/components/ui/chart-kit";
import type { MonthRow } from "@/lib/api/summary";
import { JENIS_LABEL, JENIS_ORDER, type Jenis } from "@/lib/api/types";
import { niceAxis } from "@/lib/chart-axis";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";


// Violet = money in, greys = money out; position above/below zero repeats the split without relying on colour.
const JENIS_FILL: Record<Jenis, string> = {
  pemasukan: "var(--chart-1)",
  pemasukan_tambahan: "color-mix(in srgb, var(--chart-1) 50%, var(--surface))",
  biaya_tetap: "color-mix(in srgb, var(--text-muted) 55%, var(--surface))",
  pengeluaran_rutin: "var(--text-muted)",
  cicilan_utang: "color-mix(in srgb, var(--text) 55%, var(--surface))",
};

function label(bulan: string): string {
  return `${monthLabelShort(bulan)} ${bulan.slice(2, 4)}`;
}

export function SaldoChart({ rows, buffer, mode }: { rows: MonthRow[]; buffer: number; mode: string }) {
  const reduced = useReducedMotion();
  const data = rows.map((r) => ({ ...r, label: label(r.bulan) }));
  const axis = niceAxis(Math.min(...rows.map((r) => r.saldo)), Math.max(...rows.map((r) => r.saldo)), buffer);
  return (
    <Card aria-labelledby="saldo-chart-title" index={3}>
      <CardHeader title="Saldo akhir per bulan" titleId="saldo-chart-title" eyebrow={`Mode ${mode}`} />
      <div
        role="img"
        aria-label={`Grafik saldo ${formatMonth(rows[0].bulan)} sampai ${formatMonth(rows[rows.length - 1].bulan)}`}
        className={`${CHART_GLOW_CLASS} h-64 w-full lg:h-80`}
      >
        <ResponsiveContainer width="100%" height="100%">
          <AreaChart data={data} margin={{ top: 16, right: 8, bottom: 0, left: 0 }}>
            <defs>
              <AreaGradient id="sum-saldo-fill" />
            </defs>
            <CartesianGrid vertical={false} stroke={GRID_STROKE} />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval="preserveStartEnd" minTickGap={16} tick={AXIS_TICK} />
            <YAxis
              width={60}
              tickLine={false}
              axisLine={false}
              tickFormatter={(v: number) => formatRupiahShort(v)}
              domain={axis.domain}
              ticks={axis.ticks}
              tick={AXIS_TICK}
            />
            <ReferenceLine y={0} stroke="var(--danger)" strokeDasharray="4 4" />
            <ReferenceLine y={buffer} stroke="var(--warning)" strokeDasharray="2 4" />
            <Tooltip
              cursor={<CapsuleCursor />}
              content={
                <PillTooltip<MonthRow>
                  render={(p) => (
                    <>
                      <span className="text-tooltip-fg/70">{formatMonth(p.bulan)}</span>
                      <span className="font-semibold tabular-nums">{formatRupiah(p.saldo)}</span>
                      <span className="font-semibold uppercase tracking-wide">{monthStatusLabel(p.status)}</span>
                    </>
                  )}
                />
              }
            />
            <Area
              type="monotone"
              dataKey="saldo"
              stroke="var(--chart-1)"
              strokeWidth={2.5}
              fill="url(#sum-saldo-fill)"
              isAnimationActive={!reduced}
              animationDuration={900}
              dot={(props: { cx?: number; cy?: number; payload?: MonthRow; index?: number }) => {
                const { cx, cy, payload, index } = props;
                if (cx === undefined || cy === undefined || !payload || payload.saldo >= 0) return <g key={index} />;
                return <circle key={index} cx={cx} cy={cy} r={5} fill="var(--danger)" stroke="var(--surface)" strokeWidth={2} />;
              }}
              activeDot={{ r: 6, fill: "var(--chart-1)", stroke: "var(--surface)", strokeWidth: 3 }}
            />
          </AreaChart>
        </ResponsiveContainer>
      </div>

      <ul className="mt-4 flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted">
        <li className="flex items-center gap-2">
          <span aria-hidden className="h-0.5 w-4 rounded-full bg-chart-1" />
          Saldo
        </li>
        <li className="flex items-center gap-2">
          <span aria-hidden className="size-2 rounded-full bg-danger" />
          Bulan MINUS
        </li>
        <li className="flex items-center gap-2">
          <span aria-hidden className="w-4 border-t-2 border-dashed border-danger" />
          Rp0
        </li>
        <li className="flex items-center gap-2">
          <span aria-hidden className="w-4 border-t-2 border-dotted border-warning" />
          Buffer {formatRupiah(buffer)}
        </li>
      </ul>

      <table className="sr-only">
        <caption>Saldo akhir per bulan</caption>
        <thead>
          <tr>
            <th scope="col">Bulan</th>
            <th scope="col">Saldo</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.bulan}>
              <th scope="row">{formatMonth(r.bulan)}</th>
              <td>{formatRupiah(r.saldo)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );
}

export function JenisChart({ rows, currentMonth }: { rows: MonthRow[]; currentMonth: string }) {
  const reduced = useReducedMotion();
  const [hover, setHover] = useState<string | null>(null);
  // Expenses are drawn below zero so income and spending read as two sides of the same month.
  const data = rows.map((r) => ({
    bulan: r.bulan,
    label: label(r.bulan),
    pemasukan: r.byJenis.pemasukan,
    pemasukan_tambahan: r.byJenis.pemasukan_tambahan,
    biaya_tetap: -r.byJenis.biaya_tetap,
    pengeluaran_rutin: -r.byJenis.pengeluaran_rutin,
    cicilan_utang: -r.byJenis.cicilan_utang,
  }));
  const spotlight = hover ?? (rows.some((r) => r.bulan === currentMonth) ? currentMonth : null);

  return (
    <Card aria-labelledby="jenis-chart-title" index={5}>
      <CardHeader
        title="Rincian per jenis"
        titleId="jenis-chart-title"
        eyebrow={`Pemasukan di atas garis nol, pengeluaran di bawahnya. ${spotlight ? `${formatMonth(spotlight)} disorot.` : ""}`}
      />
      <ul className="mb-4 flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted">
        {JENIS_ORDER.map((j) => (
          <li key={j} className="flex items-center gap-2">
            <span aria-hidden className="size-2.5 rounded-full" style={{ background: JENIS_FILL[j] }} />
            {JENIS_LABEL[j]}
          </li>
        ))}
      </ul>
      <div role="img" aria-label="Grafik batang bertumpuk pemasukan dan pengeluaran per jenis tiap bulan" className="h-72 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} stackOffset="sign" margin={{ top: 8, right: 8, bottom: 0, left: 0 }} barCategoryGap="22%" onMouseLeave={() => setHover(null)}>
            <CartesianGrid vertical={false} stroke={GRID_STROKE} />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval="preserveStartEnd" minTickGap={16} tick={AXIS_TICK} />
            <YAxis width={60} tickLine={false} axisLine={false} tickFormatter={(v: number) => formatRupiahShort(v)} tick={AXIS_TICK} />
            <ReferenceLine y={0} stroke="var(--border-strong)" />
            <Tooltip
              cursor={{ fill: "var(--accent)", fillOpacity: 0.08, radius: 12 }}
              content={({ active, payload }) => {
                const p = active ? (payload?.[0]?.payload as (typeof data)[number] | undefined) : undefined;
                if (!p) return null;
                return (
                  <div className="space-y-1.5 rounded-2xl bg-tooltip px-4 py-3 text-xs text-tooltip-fg shadow-xl">
                    <p className="font-medium text-tooltip-fg/70">{formatMonth(p.bulan)}</p>
                    {JENIS_ORDER.map((j) => (
                      <p key={j} className="flex items-center justify-between gap-6 tabular-nums">
                        <span className="flex items-center gap-2">
                          <span aria-hidden className="size-2 rounded-full" style={{ background: JENIS_FILL[j] }} />
                          {JENIS_LABEL[j]}
                        </span>
                        <span className="font-semibold">{formatRupiah(Math.abs(p[j]))}</span>
                      </p>
                    ))}
                  </div>
                );
              }}
            />
            {JENIS_ORDER.map((j) => (
              <Bar
                key={j}
                dataKey={j}
                name={j}
                stackId="s"
                fill={JENIS_FILL[j]}
                isAnimationActive={!reduced}
                animationDuration={600}
                onMouseEnter={(_, i) => setHover(data[i]?.bulan ?? null)}
              >
                {data.map((d) => (
                  <Cell key={d.bulan} fillOpacity={spotlight && d.bulan !== spotlight ? 0.42 : 1} />
                ))}
              </Bar>
            ))}
          </BarChart>
        </ResponsiveContainer>
      </div>
    </Card>
  );
}
