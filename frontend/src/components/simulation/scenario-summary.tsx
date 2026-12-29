import { lazy, Suspense } from "react";
import { MonthStatusBadge } from "@/components/ui/badge";
import { Card, CardHeader } from "@/components/ui/card";
import { Money } from "@/components/ui/money";
import { Skeleton } from "@/components/ui/skeleton";
import { DataTable, type Column } from "@/components/summary/data-table";
import type { ScenarioResult } from "@/lib/api/simulation";
import type { MonthStatus } from "@/lib/api/types";
import { formatMonth } from "@/lib/month";

const SimulationChart = lazy(() => import("./simulation-chart"));

type Row = { id: string; nama: string; loan: { cair: number; cicilan: number; biaya: number } | null; lowest: ScenarioResult["saldoTerendah"]; minus: number; status: MonthStatus };

function verdict(rows: Row[]): string {
  const safest = rows.reduce((a, b) => (b.lowest.saldo > a.lowest.saldo ? b : a));
  const loans = rows.flatMap((r) => (r.loan ? [{ nama: r.nama, id: r.id, biaya: r.loan.biaya }] : []));
  if (loans.length < 2) return `${safest.nama} paling aman: saldo terendahnya paling tinggi.`;
  const cheapest = loans.reduce((a, b) => (b.biaya < a.biaya ? b : a));
  return cheapest.id === safest.id
    ? `${safest.nama} paling murah dan paling aman.`
    : `${cheapest.nama} paling murah, tapi ${safest.nama} paling aman: saldo terendahnya paling tinggi.`;
}

/** Every scenario next to each other, since the tabs above show one at a time. */
export function ScenarioSummary({ results, names, buffer, statusOf }: { results: ScenarioResult[]; names: string[]; buffer: number; statusOf: (saldo: number) => MonthStatus }) {
  const rows = results.map((r, i): Row => {
    const own = new Set(r.loans.map((l) => l.nama));
    return {
      id: String(i),
      nama: names[i],
      loan: r.loans.length
        ? {
            cair: r.loans.reduce((s, l) => s + l.cair, 0),
            cicilan: r.loans.reduce((s, l) => s + l.cicilan, 0),
            biaya: r.biayaPerPinjaman.reduce((s, b) => (own.has(b.nama) ? s + b.biaya : s), 0),
          }
        : null,
      lowest: r.saldoTerendah,
      minus: r.bulanMinus,
      status: statusOf(r.saldoTerendah.saldo),
    };
  });
  const none = <span className="text-muted">–</span>;
  const columns: Column<Row>[] = [
    { id: "nama", header: "Skenario", cell: (r) => r.nama },
    { id: "cair", header: "Uang cair", align: "right", cell: (r) => (r.loan ? <Money value={r.loan.cair} /> : none) },
    { id: "cicilan", header: "Cicilan per bulan", align: "right", cell: (r) => (r.loan?.cicilan ? <Money value={r.loan.cicilan} /> : none) },
    { id: "biaya", header: "Biaya utang", align: "right", cell: (r) => (r.loan ? <Money value={r.loan.biaya} /> : none) },
    {
      id: "terendah",
      header: "Saldo terendah",
      align: "right",
      highlight: true,
      cell: (r) => (
        <>
          <Money value={r.lowest.saldo} className="font-semibold" />
          <span className="block whitespace-nowrap text-xs font-normal text-muted">{formatMonth(r.lowest.bulan)}</span>
        </>
      ),
    },
    { id: "minus", header: "Bulan minus", align: "right", cell: (r) => `${r.minus} bulan` },
    { id: "status", header: "Status", cell: (r) => <MonthStatusBadge status={r.status} />, desktopOnly: true },
  ];
  return (
    <Card aria-labelledby="ringkasan-title" index={3}>
      <CardHeader title="Ringkasan perbandingan" titleId="ringkasan-title" description={verdict(rows)} />
      <h3 className="text-sm font-semibold">Saldo akhir tiap bulan</h3>
      <p className="mb-3 mt-0.5 text-xs text-muted">Garis yang lebih tinggi berarti sisa uang lebih banyak. Merah putus-putus adalah saldo nol, titik-titik kuning adalah buffer.</p>
      <Suspense fallback={<Skeleton className="h-72 rounded-2xl" />}>
        <SimulationChart results={results} names={names} buffer={buffer} />
      </Suspense>
      <div className="mt-5">
        <DataTable caption="Ringkasan perbandingan skenario" rows={rows} rowKey={(r) => r.id} columns={columns} mobileTitle={(r) => r.nama} mobileAside={(r) => <MonthStatusBadge status={r.status} />} />
      </div>
    </Card>
  );
}
