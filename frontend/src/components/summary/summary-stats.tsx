import { Money } from "@/components/ui/money";
import type { SummaryResponse } from "@/lib/api/summary";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

export function SummaryStats({ data }: { data: SummaryResponse }) {
  const { rows, bufferMinimum } = data;
  const lowest = rows.reduce((m, r) => (r.saldo < m.saldo ? r : m), rows[0]);
  const minus = rows.filter((r) => r.status === "minus").length;
  const tipis = rows.filter((r) => r.status === "di_bawah_buffer").length;
  const last = rows[rows.length - 1];

  return (
    <section aria-label="Ringkasan rentang" className="rounded-2xl border border-border bg-surface p-5">
      <dl className="grid gap-5 sm:grid-cols-3 sm:gap-6">
        <div>
          <dt className="text-xs font-medium uppercase tracking-wider text-muted">Saldo terendah</dt>
          <dd className="mt-1 text-2xl font-semibold">
            <Money value={lowest.saldo} />
          </dd>
          <dd className="text-sm text-muted">
            {formatMonth(lowest.bulan)}
            {lowest.saldo < 0 ? <span className="font-semibold text-danger"> · MINUS</span> : null}
          </dd>
        </div>
        <div>
          <dt className="text-xs font-medium uppercase tracking-wider text-muted">Bulan bermasalah</dt>
          <dd className="mt-1 text-2xl font-semibold tabular-nums">
            {minus} <span className="text-base font-medium text-muted">minus</span>
          </dd>
          <dd className="text-sm text-muted">
            {tipis} di bawah buffer {formatRupiah(bufferMinimum)}, dari {rows.length} bulan
          </dd>
        </div>
        <div>
          <dt className="text-xs font-medium uppercase tracking-wider text-muted">Saldo akhir</dt>
          <dd className="mt-1 text-2xl font-semibold">
            <Money value={last.saldo} />
          </dd>
          <dd className="text-sm text-muted">{formatMonth(last.bulan)}</dd>
        </div>
      </dl>
    </section>
  );
}
