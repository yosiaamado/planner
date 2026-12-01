"use client";

import { Area, AreaChart, CartesianGrid, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { monthStatusLabel } from "@/components/ui/badge";
import { Card, CardHeader } from "@/components/ui/card";
import { AXIS_TICK, AreaGradient, CHART_GLOW_CLASS, CapsuleCursor, GRID_STROKE, PillTooltip, useReducedMotion } from "@/components/ui/chart-kit";
import type { Dashboard } from "@/lib/api/dashboard";
import { niceAxis } from "@/lib/chart-axis";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";
import { statusOf } from "./month-status";


type Point = { bulan: string; label: string; saldo: number };

export default function ProjectionChart({ d, index }: { d: Dashboard; index: number }) {
  const reduced = useReducedMotion();
  const buffer = d.bufferMinimum;
  const data: Point[] = d.proyeksi.map((p) => ({ bulan: p.bulan, label: monthLabelShort(p.bulan), saldo: p.saldo }));
  const axis = niceAxis(Math.min(...data.map((p) => p.saldo)), Math.max(...data.map((p) => p.saldo)), buffer, 9);

  return (
    <Card index={index} aria-labelledby="chart-title" className="flex flex-col lg:col-span-8 lg:row-span-2">
      <CardHeader title="Proyeksi saldo 13 bulan" titleId="chart-title" eyebrow="Saldo akhir tiap bulan, dari rencana dan transaksi tercatat" />

      <div
        role="img"
        aria-label={`Grafik proyeksi saldo ${formatMonth(d.proyeksi[0]?.bulan ?? d.currentMonth)} sampai ${formatMonth(d.proyeksi.at(-1)?.bulan ?? d.currentMonth)}`}
        className={`${CHART_GLOW_CLASS} min-h-72 w-full flex-1 lg:min-h-[22rem]`}
      >
        <ResponsiveContainer width="100%" height="100%">
          <AreaChart data={data} margin={{ top: 16, right: 8, bottom: 0, left: 0 }}>
            <defs>
              <AreaGradient id="proj-fill" />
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
                <PillTooltip<Point>
                  render={(p) => (
                    <>
                      <span className="text-tooltip-fg/70">{formatMonth(p.bulan)}</span>
                      <span className="font-semibold tabular-nums">{formatRupiah(p.saldo)}</span>
                      <span className="font-semibold uppercase tracking-wide">{monthStatusLabel(statusOf(p.saldo, buffer))}</span>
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
              fill="url(#proj-fill)"
              isAnimationActive={!reduced}
              animationDuration={900}
              dot={(props: { cx?: number; cy?: number; payload?: Point; index?: number }) => {
                const { cx, cy, payload, index: i } = props;
                if (cx === undefined || cy === undefined || !payload || payload.saldo >= 0) return <g key={i} />;
                return <circle key={i} cx={cx} cy={cy} r={5} fill="var(--danger)" stroke="var(--surface)" strokeWidth={2} />;
              }}
              activeDot={{ r: 6, fill: "var(--chart-1)", stroke: "var(--surface)", strokeWidth: 3 }}
            />
          </AreaChart>
        </ResponsiveContainer>
      </div>

      <ul className="mt-4 flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted">
        <li className="flex items-center gap-2"><span aria-hidden className="h-0.5 w-4 rounded-full bg-chart-1" />Saldo</li>
        <li className="flex items-center gap-2"><span aria-hidden className="size-2 rounded-full bg-danger" />Bulan MINUS</li>
        <li className="flex items-center gap-2"><span aria-hidden className="w-4 border-t-2 border-dashed border-danger" />Rp0</li>
        <li className="flex items-center gap-2"><span aria-hidden className="w-4 border-t-2 border-dotted border-warning" />Buffer {formatRupiah(buffer)}</li>
      </ul>

      <table className="sr-only">
        <caption>Proyeksi saldo per bulan</caption>
        <thead>
          <tr><th scope="col">Bulan</th><th scope="col">Saldo</th><th scope="col">Status</th></tr>
        </thead>
        <tbody>
          {data.map((p) => (
            <tr key={p.bulan}>
              <th scope="row">{formatMonth(p.bulan)}</th>
              <td>{formatRupiah(p.saldo)}</td>
              <td>{monthStatusLabel(statusOf(p.saldo, buffer))}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );
}
