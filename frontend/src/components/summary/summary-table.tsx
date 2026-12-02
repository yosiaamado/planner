import { Badge, MonthStatusBadge } from "@/components/ui/badge";
import { Card, CardHeader } from "@/components/ui/card";
import { Money } from "@/components/ui/money";
import type { MonthRow } from "@/lib/api/summary";
import { formatMonth } from "@/lib/month";
import { DataTable, type Column } from "./data-table";

function selisih(row: MonthRow, key: "masuk" | "keluar" | "sisa") {
  return row.selisihRealisasiRencana ? <Money value={row.selisihRealisasiRencana[key]} signed /> : <span className="text-muted">—</span>;
}

export function SummaryTable({ rows, currentMonth }: { rows: MonthRow[]; currentMonth: string }) {
  const showJoinPlan = rows.some((r) => !!r.joinPlan);
  const columns: Column<MonthRow>[] = [
    {
      id: "bulan",
      header: "Bulan",
      cell: (r) => (
        <span className="inline-flex items-center gap-2">
          {formatMonth(r.bulan)}
          {r.bulan === currentMonth ? <Badge tone="accent">Bulan ini</Badge> : null}
        </span>
      ),
    },
    { id: "masuk", header: "Masuk", align: "right", cell: (r) => <Money value={r.masuk} /> },
    { id: "keluar", header: "Keluar", align: "right", cell: (r) => <Money value={r.keluar} /> },
    { id: "sisa", header: "Sisa bulan", align: "right", cell: (r) => <Money value={r.sisa} /> },
    { id: "saldo", header: "Saldo utama", align: "right", highlight: true, cell: (r) => <Money value={r.saldo} className="font-semibold" /> },
    { id: "tabungan", header: "Tabungan", align: "right", cell: (r) => <Money value={r.tabungan} /> },
    ...(showJoinPlan ? [{ id: "join-plan", header: "Join Plan", align: "right" as const, cell: (r: MonthRow) => <Money value={r.joinPlan} /> }] : []),
    { id: "total-aset", header: "Total aset", align: "right", cell: (r) => <Money value={r.totalAset} /> },
    { id: "status", header: "Status", cell: (r) => <MonthStatusBadge status={r.status} />, desktopOnly: true },
    { id: "aman", header: "Ruang aman (kumulatif)", align: "right", secondary: true, cell: (r) => <Money value={r.tabunganAmanKumulatif} /> },
    { id: "expected", header: "Expected tabungan", align: "right", secondary: true, cell: (r) => <Money value={r.expectedTabungan} /> },
    { id: "target", header: "Sesuai target", align: "right", secondary: true, cell: (r) => <Money value={r.tabunganSesuaiTarget} /> },
    { id: "cicilan", header: "Sisa cicilan ke depan", align: "right", secondary: true, cell: (r) => <Money value={r.sisaCicilanKeDepan} /> },
    { id: "s-masuk", header: "Selisih masuk", align: "right", secondary: true, cell: (r) => selisih(r, "masuk") },
    { id: "s-keluar", header: "Selisih keluar", align: "right", secondary: true, cell: (r) => selisih(r, "keluar") },
    { id: "s-sisa", header: "Selisih sisa", align: "right", secondary: true, cell: (r) => selisih(r, "sisa") },
  ];

  return (
    <Card aria-labelledby="table-title" index={4}>
      <CardHeader title="Tabel per bulan" titleId="table-title" eyebrow="Selisih = realisasi dikurangi rencana, hanya untuk bulan yang sudah berjalan." />
      <DataTable
        caption="Ringkasan per bulan"
        rows={rows}
        rowKey={(r) => r.bulan}
        columns={columns}
        rowClass={(r) => (r.status === "minus" ? "bg-danger-soft" : undefined)}
        mobileTitle={(r) => (
          <span className="inline-flex flex-wrap items-center gap-2">
            {formatMonth(r.bulan)}
            {r.bulan === currentMonth ? <Badge tone="accent">Bulan ini</Badge> : null}
          </span>
        )}
        mobileAside={(r) => <MonthStatusBadge status={r.status} />}
      />
    </Card>
  );
}
