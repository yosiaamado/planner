"use client";

import { BookmarkPlus, Rocket } from "lucide-react";
import { lazy, Suspense, useState } from "react";
import { Badge, MonthStatusBadge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { Field, Select } from "@/components/ui/field";
import { Money } from "@/components/ui/money";
import { Skeleton } from "@/components/ui/skeleton";
import { Stat } from "@/components/ui/stat";
import { DataTable, type Column } from "@/components/summary/data-table";
import type { ScenarioResult } from "@/lib/api/simulation";
import type { MonthStatus } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";
import { ScenarioSwatch } from "./scenario-style";

const SimulationChart = lazy(() => import("./simulation-chart"));

function statusOf(saldo: number, buffer: number): MonthStatus {
  return saldo < 0 ? "minus" : saldo < buffer ? "di_bawah_buffer" : "aman";
}

function percent(f: number): string {
  return `${(f * 100).toLocaleString("id-ID", { maximumFractionDigits: 1 })}%`;
}

const STATUS_DELTA = {
  minus: { label: "MINUS", tone: "danger", trend: "down" },
  di_bawah_buffer: { label: "Di bawah buffer", tone: "warning" },
  aman: { label: "Aman", tone: "success", trend: "up" },
} as const;

const GRID_COLS = ["", "xl:grid-cols-3", "", "md:grid-cols-3", "xl:grid-cols-4"];

type CardProps = {
  index: number;
  best: boolean;
  name: string;
  result: ScenarioResult;
  buffer: number;
  stale: boolean;
  canApply: boolean;
  onSave: () => void;
  onApply: () => void;
  saving: boolean;
};

function ResultCard({ index, best, name, result: r, buffer, stale, canApply, onSave, onApply, saving }: CardProps) {
  const status = statusOf(r.saldoTerendah.saldo, buffer);
  return (
    <Card as="article" aria-label={`Hasil ${name}`} index={index} className="flex flex-col">
      <div className="flex items-start justify-between gap-3">
        <h3 className="flex min-w-0 items-center gap-2 break-words text-base font-semibold">
          <ScenarioSwatch index={index} />
          <span className="min-w-0 break-words">{name}</span>
        </h3>
        <div className="flex shrink-0 flex-wrap justify-end gap-1.5">
          {best ? <Badge tone="accent">Paling aman</Badge> : null}
          {stale ? <Badge tone="warning">Belum diperbarui</Badge> : null}
        </div>
      </div>

      <Stat
        className="mt-5"
        size="md"
        label="Saldo terendah"
        amount={r.saldoTerendah.saldo}
        format={formatRupiah}
        negative={r.saldoTerendah.saldo < 0}
        delta={STATUS_DELTA[status]}
        caption={formatMonth(r.saldoTerendah.bulan)}
      />

      <dl className="mt-5 space-y-2.5 border-t border-border pt-4 text-sm">
        {r.loans.map((l) => (
          <div key={l.nama} className="space-y-1 rounded-2xl bg-surface-2 p-3">
            <dt className="font-medium">{l.nama}</dt>
            <dd className="grid grid-cols-3 gap-2 text-xs text-muted">
              <span>
                Pokok
                <span className="block text-sm tabular-nums text-text">{formatRupiah(l.pokok)}</span>
              </span>
              <span>
                Cair
                <span className="block text-sm tabular-nums text-text">{formatRupiah(l.cair)}</span>
              </span>
              <span>
                Cicilan
                <span className="block text-sm tabular-nums text-text">{l.cicilan > 0 ? formatRupiah(l.cicilan) : "—"}</span>
              </span>
            </dd>
          </div>
        ))}
        <Row label="Bulan minus" value={`${r.bulanMinus} bulan`} danger={r.bulanMinus > 0} />
        <Row label="Di bawah buffer" value={`${r.bulanDiBawahBuffer} bulan`} />
        <Row label="Total biaya utang" value={formatRupiah(r.totalBiayaUtang)} />
        {r.cicilan.map((c) => (
          <Row key={c.nama} label="Cicilan per bulan" value={`${formatRupiah(c.cicilanPerBulan)} · ${percent(c.persenGaji)} gaji`} />
        ))}
        <Row label={`Saldo ${formatMonth(r.saldoAkhir.bulan)}`} value={formatRupiah(r.saldoAkhir.saldo)} danger={r.saldoAkhir.saldo < 0} />
      </dl>

      <div className="mt-auto flex flex-col gap-2 pt-5 sm:flex-row xl:flex-col">
        <Button variant="secondary" onClick={onSave} disabled={saving} aria-label={`Simpan ${name}`}>
          <BookmarkPlus className="size-4" aria-hidden />
          Simpan
        </Button>
        {canApply ? (
          <Button onClick={onApply} aria-label={`Terapkan ${name}`}>
            <Rocket className="size-4" aria-hidden />
            Terapkan
          </Button>
        ) : null}
      </div>
    </Card>
  );
}

function Row({ label, value, danger }: { label: string; value: string; danger?: boolean }) {
  return (
    <div className="flex items-baseline justify-between gap-3">
      <dt className="text-muted">{label}</dt>
      <dd className={`text-right font-medium tabular-nums ${danger ? "text-danger" : ""}`}>{value}</dd>
    </div>
  );
}

type Month = ScenarioResult["months"][number];

export function ScenarioResults({
  results,
  names,
  buffer,
  stale,
  canApply,
  onSave,
  onApply,
  saving,
}: {
  results: ScenarioResult[];
  names: string[];
  buffer: number;
  stale: boolean;
  canApply: boolean[];
  onSave: (i: number) => void;
  onApply: (i: number) => void;
  saving: boolean;
}) {
  const [picked, setPicked] = useState(0);
  const index = Math.min(picked, results.length - 1);
  const bestIndex = results.reduce((best, r, i) => (r.saldoTerendah.saldo > results[best].saldoTerendah.saldo ? i : best), 0);

  const columns: Column<Month>[] = [
    { id: "bulan", header: "Bulan", cell: (m) => formatMonth(m.bulan) },
    { id: "p1", header: "Pemasukan", align: "right", cell: (m) => <Money value={m.byJenis.pemasukan} /> },
    { id: "p2", header: "Pemasukan tambahan", align: "right", cell: (m) => <Money value={m.byJenis.pemasukan_tambahan} /> },
    { id: "k1", header: "Pengeluaran rutin", align: "right", cell: (m) => <Money value={m.byJenis.pengeluaran_rutin} /> },
    { id: "k2", header: "Cicilan utang", align: "right", cell: (m) => <Money value={m.byJenis.cicilan_utang} /> },
    { id: "saldo", header: "Saldo akhir", align: "right", highlight: true, cell: (m) => <Money value={m.saldo} className="font-semibold" /> },
    { id: "status", header: "Status", cell: (m) => <MonthStatusBadge status={m.status} />, desktopOnly: true },
  ];

  return (
    <section aria-labelledby="hasil-title" className="space-y-4">
      <h2 id="hasil-title" className="px-1 text-lg font-semibold tracking-tight">
        Hasil simulasi
      </h2>
      <div className={cn("grid gap-3 md:grid-cols-2 lg:gap-4", GRID_COLS[Math.min(results.length, 4)])}>
        {results.map((r, i) => (
          <ResultCard key={i} index={i} best={results.length > 1 && i === bestIndex} name={names[i]} result={r} buffer={buffer} stale={stale} canApply={canApply[i]} saving={saving} onSave={() => onSave(i)} onApply={() => onApply(i)} />
        ))}
      </div>

      <Suspense fallback={<Skeleton className="h-96 rounded-3xl" />}>
        <SimulationChart results={results} names={names} buffer={buffer} />
      </Suspense>

      <Card aria-labelledby="bulanan-title" index={2}>
        <CardHeader
          title="Tabel saldo per bulan"
          titleId="bulanan-title"
          action={
            results.length > 1 ? (
              <div className="w-40 shrink-0 sm:w-60">
                <Field label="Skenario">
                  {(p) => (
                    <Select {...p} value={index} onChange={(e) => setPicked(Number(e.target.value))}>
                      {names.map((n, i) => (
                        <option key={i} value={i}>
                          {n}
                        </option>
                      ))}
                    </Select>
                  )}
                </Field>
              </div>
            ) : null
          }
        />
        <div>
          <DataTable
            caption={`Saldo per bulan ${names[index]}`}
            rows={results[index].months}
            rowKey={(m) => m.bulan}
            columns={columns}
            rowClass={(m) => (m.status === "minus" ? "bg-danger-soft" : undefined)}
            mobileTitle={(m) => formatMonth(m.bulan)}
            mobileAside={(m) => <MonthStatusBadge status={m.status} />}
          />
        </div>
      </Card>
    </section>
  );
}
