import { Card } from "@/components/ui/card";
import { Stat } from "@/components/ui/stat";
import type { SummaryResponse } from "@/lib/api/summary";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

export function SummaryStats({ data }: { data: SummaryResponse }) {
  const { rows, bufferMinimum } = data;
  const lowest = rows.reduce((m, r) => (r.saldo < m.saldo ? r : m), rows[0]);
  const minus = rows.filter((r) => r.status === "minus").length;
  const tipis = rows.filter((r) => r.status === "di_bawah_buffer").length;
  const first = rows[0];
  const last = rows[rows.length - 1];
  const change = last.saldo - first.saldo;

  const lowestDelta =
    lowest.status === "minus"
      ? { label: "MINUS", tone: "danger" as const, trend: "down" as const }
      : lowest.status === "di_bawah_buffer"
        ? { label: "Di bawah buffer", tone: "warning" as const }
        : { label: "Aman", tone: "success" as const, trend: "up" as const };

  return (
    <section aria-label="Ringkasan rentang" className="grid gap-3 lg:grid-cols-3 lg:gap-4">
      <Card as="div" index={0}>
        <Stat label="Saldo terendah" amount={lowest.saldo} format={formatRupiah} negative={lowest.saldo < 0} delta={lowestDelta} caption={formatMonth(lowest.bulan)} />
      </Card>
      <Card as="div" index={1}>
        <Stat
          label="Bulan bermasalah"
          value={String(minus)}
          delta={minus > 0 ? { label: "bulan MINUS", tone: "danger", trend: "down" } : { label: "Tanpa minus", tone: "success", trend: "up" }}
          caption={`${tipis} di bawah buffer ${formatRupiah(bufferMinimum)}, dari ${rows.length} bulan`}
        />
      </Card>
      <Card as="div" index={2}>
        <Stat
          label="Saldo akhir"
          amount={last.saldo}
          format={formatRupiah}
          negative={last.saldo < 0}
          delta={
            rows.length > 1 && change !== 0
              ? { label: `${change > 0 ? "+" : "-"}${formatRupiah(Math.abs(change))}`, tone: change > 0 ? "success" : "danger", trend: change > 0 ? "up" : "down" }
              : undefined
          }
          caption={rows.length > 1 ? `${formatMonth(last.bulan)}, dibanding ${formatMonth(first.bulan)}` : formatMonth(last.bulan)}
        />
      </Card>
    </section>
  );
}
