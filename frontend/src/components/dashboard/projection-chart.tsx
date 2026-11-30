"use client";

import { useSyncExternalStore } from "react";
import { CartesianGrid, Line, LineChart, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { MonthStatusBadge } from "@/components/ui/badge";
import type { Dashboard } from "@/lib/api/dashboard";
import type { MonthStatus } from "@/lib/api/types";
import { formatRupiah, formatRupiahShort } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";

function statusOf(saldo: number, buffer: number): MonthStatus {
  return saldo < 0 ? "minus" : saldo < buffer ? "di_bawah_buffer" : "aman";
}

const REDUCED = "(prefers-reduced-motion: reduce)";

function useReducedMotion() {
  return useSyncExternalStore(
    (cb) => {
      const mq = window.matchMedia(REDUCED);
      mq.addEventListener("change", cb);
      return () => mq.removeEventListener("change", cb);
    },
    () => window.matchMedia(REDUCED).matches,
    () => false,
  );
}

const STEP = 5_000_000;

type Point = { bulan: string; label: string; saldo: number };

function TooltipBody({ active, payload, buffer }: { active?: boolean; payload?: { payload: Point }[]; buffer: number }) {
  if (!active || !payload?.length) return null;
  const p = payload[0].payload;
  return (
    <div className="rounded-lg border border-border bg-surface px-3 py-2 text-sm shadow-md">
      <p className="text-xs text-muted">{formatMonth(p.bulan)}</p>
      <p className={`font-semibold tabular-nums ${p.saldo < 0 ? "text-danger" : ""}`}>{formatRupiah(p.saldo)}</p>
      <div className="mt-1">
        <MonthStatusBadge status={statusOf(p.saldo, buffer)} />
      </div>
    </div>
  );
}

export default function ProjectionChart({ d }: { d: Dashboard }) {
  const reduced = useReducedMotion();
  const buffer = d.bufferMinimum;
  const data: Point[] = d.proyeksi.map((p) => ({ bulan: p.bulan, label: monthLabelShort(p.bulan), saldo: p.saldo }));

  return (
    <section aria-labelledby="chart-title" className="rounded-2xl border border-border bg-surface p-5">
      <h2 id="chart-title" className="text-base font-semibold">
        Proyeksi saldo 13 bulan
      </h2>
      <p className="text-sm text-muted">Saldo akhir tiap bulan, dari rencana dan transaksi yang sudah tercatat.</p>

      <div role="img" aria-label={`Grafik proyeksi saldo ${formatMonth(d.proyeksi[0]?.bulan ?? d.currentMonth)} sampai ${formatMonth(d.proyeksi.at(-1)?.bulan ?? d.currentMonth)}`} className="mt-4 h-64 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
            <CartesianGrid vertical={false} stroke="var(--border)" />
            <XAxis dataKey="label" tickLine={false} axisLine={false} interval="preserveStartEnd" minTickGap={16} tick={{ fill: "var(--text-muted)", fontSize: 12 }} />
            <YAxis
              width={60}
              tickLine={false}
              axisLine={false}
              tickFormatter={(v: number) => formatRupiahShort(v)}
              domain={[(min: number) => Math.floor(Math.min(min, 0) / STEP) * STEP, (max: number) => Math.ceil(Math.max(max, buffer) / STEP) * STEP]}
              tick={{ fill: "var(--text-muted)", fontSize: 12 }}
            />
            <ReferenceLine y={0} stroke="var(--danger)" strokeDasharray="4 4" />
            <ReferenceLine y={buffer} stroke="var(--warning)" strokeDasharray="2 4" />
            <Tooltip content={<TooltipBody buffer={buffer} />} cursor={{ stroke: "var(--border)" }} />
            <Line
              type="monotone"
              dataKey="saldo"
              stroke="var(--accent)"
              strokeWidth={2.5}
              isAnimationActive={!reduced}
              animationDuration={600}
              dot={(props: { cx?: number; cy?: number; payload?: Point; index?: number }) => {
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

      <ul className="mt-3 flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted">
        <li className="flex items-center gap-2"><span aria-hidden className="h-0.5 w-4 bg-accent" />Saldo</li>
        <li className="flex items-center gap-2"><span aria-hidden className="h-0.5 w-4 border-t-2 border-dashed border-danger" />Rp0</li>
        <li className="flex items-center gap-2"><span aria-hidden className="h-0.5 w-4 border-t-2 border-dotted border-warning" />Buffer {formatRupiah(buffer)}</li>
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
              <td>{{ aman: "Aman", di_bawah_buffer: "Di bawah buffer", minus: "MINUS" }[statusOf(p.saldo, buffer)]}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  );
}
