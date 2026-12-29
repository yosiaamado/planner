"use client";

import { BookmarkPlus, Rocket, ShieldCheck } from "lucide-react";
import { lazy, Suspense } from "react";
import { Badge, MonthStatusBadge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { Money } from "@/components/ui/money";
import { Skeleton } from "@/components/ui/skeleton";
import { Stat } from "@/components/ui/stat";
import { DataTable, type Column } from "@/components/summary/data-table";
import { useDailyLinks } from "@/lib/api/daily-reports";
import type { ScenarioResult } from "@/lib/api/simulation";
import type { MonthStatus } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";
import { ScenarioSummary } from "./scenario-summary";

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

type CardProps = {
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

function ResultCard({ best, name, result: r, buffer, stale, canApply, onSave, onApply, saving }: CardProps) {
  const status = statusOf(r.saldoTerendah.saldo, buffer);
  return (
    <Card as="article" aria-label={`Hasil ${name}`} index={0} className="flex flex-col md:grid md:grid-cols-2 md:gap-x-8">
      <div className="col-span-full flex items-start justify-between gap-3">
        <h3 className="min-w-0 break-words text-base font-semibold">{name}</h3>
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

      <dl className="mt-5 space-y-2.5 border-t border-border pt-4 text-sm md:border-t-0 md:pt-0">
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

      <div className="col-span-full mt-auto flex flex-col gap-2 pt-5 sm:flex-row">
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

function newInstalments(m: Month): number {
  return m.lines.reduce((sum, l) => (l.source === "scenario" && l.jenis === "cicilan_utang" ? sum + l.nominal : sum), 0);
}

/** One-off or unplanned spending added by the scenario, named when it is all the same thing. */
function addedSpending(m: Month): { nominal: number; what: string } {
  const added = m.lines.filter((l) => l.source === "scenario" && l.jenis === "pengeluaran_rutin");
  const labels = new Set(added.map((l) => l.label));
  return { nominal: added.reduce((sum, l) => sum + l.nominal, 0), what: labels.size === 1 ? added[0].label.toLowerCase() : "tambahan" };
}

function Note({ children }: { children: React.ReactNode }) {
  return <span className="block whitespace-nowrap text-xs font-normal text-muted">{children}</span>;
}

function InstalmentCell({ month }: { month: Month }) {
  const added = newInstalments(month);
  return (
    <>
      <Money value={month.byJenis.cicilan_utang} />
      {added > 0 ? <Note>termasuk {formatRupiah(added)} baru</Note> : null}
    </>
  );
}

function PaidCell({ month }: { month: Month }) {
  const paid = month.terbayar.cicilan_utang;
  if (paid === 0) return <span className="text-muted">–</span>;
  const left = month.byJenis.cicilan_utang - paid;
  return (
    <>
      <Money value={paid} />
      <Note>{left > 0 ? `sisa ${formatRupiah(left)}` : "lunas"}</Note>
    </>
  );
}

function RoutineCell({ month }: { month: Month }) {
  const paid = month.terbayar.pengeluaran_rutin;
  const added = addedSpending(month);
  return (
    <>
      <Money value={month.byJenis.pengeluaran_rutin} />
      {added.nominal > 0 ? <Note>termasuk {formatRupiah(added.nominal)} {added.what}</Note> : null}
      {paid > 0 ? <Note>terbayar {formatRupiah(paid)}</Note> : null}
    </>
  );
}

/** What the salary leaves after instalments and fixed costs. Fixed is every routine platform except the one the daily budget spends from. */
function leftover(month: Month, daily: string | undefined) {
  const fixed = month.lines.filter((l) => l.source === "platform" && l.jenis === "pengeluaran_rutin" && l.label !== daily);
  const cost = fixed.reduce((sum, l) => sum + l.nominal, 0);
  return { fixed, cost, sisa: month.byJenis.pemasukan - month.byJenis.cicilan_utang - cost };
}

function LeftoverCell({ month, daily }: { month: Month; daily: string | undefined }) {
  const { fixed, cost, sisa } = leftover(month, daily);
  return (
    <>
      <Money value={sisa} />
      {cost > 0 ? <Note>setelah {fixed.length === 1 ? fixed[0].label : "biaya tetap"} {formatRupiah(cost)}</Note> : null}
    </>
  );
}

function BalanceCell({ month }: { month: Month }) {
  return (
    <>
      <Money value={month.saldo} className="font-semibold" />
      {month.penyesuaian !== 0 ? <Note>penyesuaian {formatRupiah(month.penyesuaian)}</Note> : null}
      {month.keTabungan !== 0 ? <Note>ke tabungan {formatRupiah(month.keTabungan)}</Note> : null}
    </>
  );
}

export function ScenarioResults({
  results,
  names,
  shown,
  onShow,
  buffer,
  stale,
  canApply,
  onSave,
  onApply,
  saving,
}: {
  results: ScenarioResult[];
  names: string[];
  shown: number;
  onShow: (i: number) => void;
  buffer: number;
  stale: boolean;
  canApply: boolean[];
  onSave: (i: number) => void;
  onApply: (i: number) => void;
  saving: boolean;
}) {
  const links = useDailyLinks();
  const daily = links.data?.expense?.name;
  const index = Math.min(shown, results.length - 1);
  const many = results.length > 1;
  const bestIndex = results.reduce((best, r, i) => (r.saldoTerendah.saldo > results[best].saldoTerendah.saldo ? i : best), 0);

  // The whole row turns red only when the month itself falls short as well; a balance dragged below zero by earlier months marks just its cell.
  const shortRow = (m: Month) => m.saldo < 0 && !!links.data && leftover(m, daily).sisa < 0;

  const columns: Column<Month>[] = [
    { id: "bulan", header: "Bulan", cell: (m) => formatMonth(m.bulan) },
    { id: "p1", header: "Pemasukan", align: "right", cell: (m) => <Money value={m.byJenis.pemasukan} /> },
    { id: "k2", header: "Cicilan utang", align: "right", cell: (m) => <InstalmentCell month={m} /> },
    { id: "paid", header: "Terbayar", align: "right", cell: (m) => <PaidCell month={m} /> },
    { id: "p2", header: "Pemasukan tambahan", align: "right", cell: (m) => <Money value={m.byJenis.pemasukan_tambahan} /> },
    { id: "k1", header: "Pengeluaran rutin", align: "right", cell: (m) => <RoutineCell month={m} /> },
    ...(links.data ? [{ id: "sisa", header: "Sisa bulan itu", align: "right" as const, cell: (m: Month) => <LeftoverCell month={m} daily={daily} /> }] : []),
    { id: "saldo", header: "Saldo akhir", align: "right", highlight: true, cell: (m) => <BalanceCell month={m} />, cellClass: (m) => (m.saldo < 0 && !shortRow(m) ? "bg-danger-soft" : undefined) },
    { id: "status", header: "Status", cell: (m) => <MonthStatusBadge status={m.status} />, desktopOnly: true },
  ];

  const panel = (
    <>
      <ResultCard best={many && index === bestIndex} name={names[index]} result={results[index]} buffer={buffer} stale={stale} canApply={canApply[index]} saving={saving} onSave={() => onSave(index)} onApply={() => onApply(index)} />

      <Card aria-labelledby="sim-chart-title" index={1}>
        <CardHeader title="Saldo per bulan" titleId="sim-chart-title" description="Garis merah putus-putus adalah saldo nol, titik-titik kuning adalah buffer. Saldo yang aman selalu di atas keduanya." />
        <Suspense fallback={<Skeleton className="h-72 rounded-2xl" />}>
          <SimulationChart results={[results[index]]} names={[names[index]]} buffer={buffer} />
        </Suspense>
      </Card>

      <Card aria-labelledby="bulanan-title" index={2}>
        <CardHeader
          title="Tabel saldo per bulan"
          titleId="bulanan-title"
          description={`Berangkat dari Rencana dan transaksi Anda yang sebenarnya. Terbayar adalah bagian cicilan utang yang sudah dibayar, jadi tidak dikurangi dua kali. ${results[index].loans.length > 0 ? "Cicilan utang sudah termasuk cicilan pinjaman baru." : "Skenario ini tanpa pinjaman baru."}${links.data ? ` Sisa bulan itu adalah pemasukan dikurangi cicilan utang dan biaya tetap seperti kos, belum dikurangi ${daily ?? "belanja harian"} dan tanpa saldo bulan sebelumnya. Satu baris merah kalau Sisa bulan itu dan Saldo akhir sama-sama minus.` : ""}`}
        />
        <div>
          <DataTable
            caption={`Saldo per bulan ${names[index]}`}
            rows={results[index].months}
            rowKey={(m) => m.bulan}
            columns={columns}
            rowClass={(m) => (shortRow(m) ? "bg-danger-soft" : undefined)}
            mobileTitle={(m) => formatMonth(m.bulan)}
            mobileAside={(m) => <MonthStatusBadge status={m.status} />}
          />
        </div>
      </Card>
    </>
  );

  return (
    <section aria-labelledby="hasil-title" className="space-y-4">
      <div className="px-1">
        <h2 id="hasil-title" className="text-lg font-semibold tracking-tight">
          Hasil simulasi
        </h2>
        <p className="mt-1 max-w-2xl text-sm text-muted">Tekan Simpan kalau skenarionya mau dibuka lagi nanti. Terapkan membuat pinjamannya sungguhan di Rencana.</p>
      </div>
      {many ? (
        <div>
          <div role="tablist" aria-label="Hasil per skenario" className="flex gap-1 overflow-x-auto px-3 pt-1 lg:px-5">
            {names.map((n, i) => (
              <button
                key={i}
                type="button"
                role="tab"
                id={`hasil-tab-${i}`}
                aria-selected={i === index}
                aria-controls="hasil-panel"
                aria-label={i === bestIndex ? `${n}, paling aman` : undefined}
                onClick={() => onShow(i)}
                className={cn(
                  "flex min-h-11 min-w-0 max-w-52 shrink-0 items-center gap-2 rounded-t-2xl px-4 text-sm font-semibold transition-colors duration-150",
                  i === index ? "bg-surface-2 text-text" : "text-muted hover:text-text",
                )}
              >
                <span className="truncate">{n}</span>
                {i === bestIndex ? <ShieldCheck aria-hidden className="size-4 shrink-0 text-success" /> : null}
              </button>
            ))}
          </div>
          <div key={index} role="tabpanel" id="hasil-panel" aria-labelledby={`hasil-tab-${index}`} className="space-y-3 rounded-3xl bg-surface-2 p-2 lg:space-y-4 lg:p-4">
            {panel}
          </div>
        </div>
      ) : (
        panel
      )}
      {many ? <ScenarioSummary results={results} names={names} buffer={buffer} statusOf={(saldo) => statusOf(saldo, buffer)} /> : null}
    </section>
  );
}
