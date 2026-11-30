import { Badge, MonthStatusBadge } from "@/components/ui/badge";
import { Money } from "@/components/ui/money";
import type { MonthRow } from "@/lib/api/summary";
import { formatMonth } from "@/lib/month";
import { DataTable, type Column } from "./data-table";

function selisih(row: MonthRow, key: "masuk" | "keluar" | "sisa") {
  return row.selisihRealisasiRencana ? <Money value={row.selisihRealisasiRencana[key]} signed /> : <span className="text-muted">—</span>;
}

export function SummaryTable({ rows, currentMonth }: { rows: MonthRow[]; currentMonth: string }) {
  const columns: Column<MonthRow>[] = [
    {
      id: "bulan",
      header: "Bulan",
      cell: (r) => (
        <span className="inline-flex items-center gap-2">
          {formatMonth(r.bulan)}
          {r.bulan === currentMonth ? <Badge>Bulan ini</Badge> : null}
        </span>
      ),
    },
    { id: "masuk", header: "Masuk", align: "right", cell: (r) => <Money value={r.masuk} /> },
    { id: "keluar", header: "Keluar", align: "right", cell: (r) => <Money value={r.keluar} /> },
    { id: "sisa", header: "Sisa bulan", align: "right", cell: (r) => <Money value={r.sisa} /> },
    { id: "saldo", header: "Saldo", align: "right", cell: (r) => <Money value={r.saldo} className="font-semibold" /> },
    { id: "status", header: "Status", cell: (r) => <MonthStatusBadge status={r.status} />, desktopOnly: true },
    { id: "aman", header: "Tabungan aman (kumulatif)", align: "right", cell: (r) => <Money value={r.tabunganAmanKumulatif} /> },
    { id: "expected", header: "Expected tabungan", align: "right", cell: (r) => <Money value={r.expectedTabungan} /> },
    { id: "target", header: "Sesuai target", align: "right", cell: (r) => <Money value={r.tabunganSesuaiTarget} /> },
    { id: "cicilan", header: "Sisa cicilan ke depan", align: "right", cell: (r) => <Money value={r.sisaCicilanKeDepan} /> },
    { id: "s-masuk", header: "Selisih masuk", align: "right", cell: (r) => selisih(r, "masuk") },
    { id: "s-keluar", header: "Selisih keluar", align: "right", cell: (r) => selisih(r, "keluar") },
    { id: "s-sisa", header: "Selisih sisa", align: "right", cell: (r) => selisih(r, "sisa") },
  ];

  return (
    <section aria-labelledby="table-title" className="rounded-2xl border border-border bg-surface p-5">
      <h2 id="table-title" className="text-base font-semibold">
        Tabel per bulan
      </h2>
      <p className="text-sm text-muted">Selisih = realisasi dikurangi rencana, hanya untuk bulan yang sudah berjalan.</p>
      <div className="mt-3">
        <DataTable
          caption="Ringkasan per bulan"
          rows={rows}
          rowKey={(r) => r.bulan}
          columns={columns}
          rowClass={(r) => (r.status === "minus" ? "bg-danger-soft" : undefined)}
          mobileTitle={(r) => (
            <span className="inline-flex flex-wrap items-center gap-2">
              {formatMonth(r.bulan)}
              {r.bulan === currentMonth ? <Badge>Bulan ini</Badge> : null}
            </span>
          )}
          mobileAside={(r) => <MonthStatusBadge status={r.status} />}
        />
      </div>
    </section>
  );
}
