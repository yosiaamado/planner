"use client";

import { Bar, BarChart, CartesianGrid, Legend, Line, LineChart, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { MonthStatusBadge } from "@/components/ui/badge";
import type { MonthRow } from "@/lib/api/summary";
import { JENIS_LABEL, JENIS_ORDER, type Jenis } from "@/lib/api/types";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";
import { AXIS_TICK, useReducedMotion } from "./chart-utils";

const STEP = 5_000_000;

const JENIS_FILL: Record<Jenis, string> = {
  pemasukan: "var(--accent)",
  pemasukan_tambahan: "color-mix(in srgb, var(--accent) 45%, var(--surface))",
  pengeluaran_rutin: "var(--text-muted)",
  cicilan_utang: "var(--text)",
};

function label(bulan: string): string {
  return `${monthLabelShort(bulan)} ${bulan.slice(2, 4)}`;
}

export function SaldoChart({ rows, buffer, mode }: { rows: MonthRow[]; buffer: number; mode: string }) {
  const reduced = useReducedMotion();
  const data = rows.map((r) => ({ ...r, label: label(r.bulan) }));
  return (
    <section aria-labelledby="saldo-chart-title" className="rounded-2xl border border-border bg-surface p-5">
      <h2 id="saldo-chart-title" className="text-base font-semibold">
        Saldo akhir per bulan
      </h2>
      <p className="text-sm text-muted">Mode {mode}. Garis putus-putus merah menandai Rp0, titik-titik kuning menandai buffer.</p>
      <div role="img" aria-label={`Grafik saldo ${formatMonth(rows[0].bulan)} sampai ${formatMonth(rows[rows.length - 1].bulan)}`} className="mt-4 h-64 w-full">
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
            <ReferenceLine y={buffer} stroke="var(--warning)" strokeDasharray="2 4" />
            <Tooltip
              cursor={{ stroke: "var(--border)" }}
              content={({ active, payload }) => {
                const p = active ? (payload?.[0]?.payload as MonthRow | undefined) : undefined;
                if (!p) return null;
                return (
                  <div className="rounded-lg border border-border bg-surface px-3 py-2 text-sm shadow-md">
                    <p className="text-xs text-muted">{formatMonth(p.bulan)}</p>
                    <p className={`font-semibold tabular-nums ${p.saldo < 0 ? "text-danger" : ""}`}>{formatRupiah(p.saldo)}</p>
                    <div className="mt-1">
                      <MonthStatusBadge status={p.status} />
                    </div>
                  </div>
                );
              }}
            />
            <Line
              type="monotone"
              dataKey="saldo"
              stroke="var(--accent)"
              strokeWidth={2.5}
              isAnimationActive={!reduced}
              animationDuration={600}
              dot={(props: { cx?: number; cy?: number; payload?: MonthRow; index?: number }) => {
                const { cx, cy, payload, index } = props;
                if (cx === undefined || cy === undefined || !payload) return <g key={index} />;
                const neg = payload.saldo < 0;
                return <circle key={index} cx={cx} cy={cy} r={neg ? 5 : 3} fill={neg ? "var(--danger)" : "var(--accent)"} stroke="var(--surface)" strokeWidth={2} />;
              }}
              activeDot={{ r: 6 }}
            />
          </LineChart>
        </ResponsiveContainer>
      </div>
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
    </section>
  );
}

export function JenisChart({ rows }: { rows: MonthRow[] }) {
  const reduced = useReducedMotion();
  // Expenses are drawn below zero so income and spending read as two sides of the same month.
  const data = rows.map((r) => ({
    bulan: r.bulan,
    label: label(r.bulan),
    pemasukan: r.byJenis.pemasukan,
    pemasukan_tambahan: r.byJenis.pemasukan_tambahan,
    pengeluaran_rutin: -r.byJenis.pengeluaran_rutin,
    cicilan_utang: -r.byJenis.cicilan_utang,
  }));
  return (
    <section aria-labelledby="jenis-chart-title" className="rounded-2xl border border-border bg-surface p-5">
      <h2 id="jenis-chart-title" className="text-base font-semibold">
        Rincian per jenis
      </h2>
      <p className="text-sm text-muted">Pemasukan di atas garis nol, pengeluaran di bawahnya.</p>
      <div role="img" aria-label="Grafik batang bertumpuk pemasukan dan pengeluaran per jenis tiap bulan" className="mt-4 h-72 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} stackOffset="sign" margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
            <CartesianGrid vertical={false} stroke="var(--border)" />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval="preserveStartEnd" minTickGap={16} tick={AXIS_TICK} />
            <YAxis width={64} tickLine={false} axisLine={false} tickFormatter={(v: number) => formatRupiahShort(v)} tick={AXIS_TICK} />
            <ReferenceLine y={0} stroke="var(--text-muted)" />
            <Tooltip
              cursor={{ fill: "var(--surface-2)" }}
              content={({ active, payload }) => {
                const p = active ? (payload?.[0]?.payload as (typeof data)[number] | undefined) : undefined;
                if (!p) return null;
                return (
                  <div className="space-y-1 rounded-lg border border-border bg-surface px-3 py-2 text-sm shadow-md">
                    <p className="text-xs text-muted">{formatMonth(p.bulan)}</p>
                    {JENIS_ORDER.map((j) => (
                      <p key={j} className="flex items-center justify-between gap-4 tabular-nums">
                        <span className="flex items-center gap-2 text-muted">
                          <span aria-hidden className="size-2.5 rounded-sm" style={{ background: JENIS_FILL[j] }} />
                          {JENIS_LABEL[j]}
                        </span>
                        <span className="font-medium">{formatRupiah(Math.abs(p[j]))}</span>
                      </p>
                    ))}
                  </div>
                );
              }}
            />
            <Legend
              iconType="square"
              iconSize={10}
              formatter={(v: string) => <span className="text-xs text-muted">{JENIS_LABEL[v as Jenis]}</span>}
            />
            {JENIS_ORDER.map((j) => (
              <Bar key={j} dataKey={j} name={j} stackId="s" fill={JENIS_FILL[j]} isAnimationActive={!reduced} animationDuration={500} />
            ))}
          </BarChart>
        </ResponsiveContainer>
      </div>
    </section>
  );
}
