import type { Loan } from "@/lib/api/loans";
import { formatPercent, formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

export function LoanMetrics({ loan, hero = false }: { loan: Loan; hero?: boolean }) {
  const m = loan.metrics;
  const rows: { label: string; value: string }[] = [
    { label: "Pokok", value: loan.pokok === null ? "—" : formatRupiah(loan.pokok) },
    { label: "Dana cair", value: formatRupiah(loan.cair) },
    { label: "Potongan awal", value: m.potonganAwal === null ? "—" : formatRupiah(m.potonganAwal) },
    { label: "Total dibayar", value: formatRupiah(m.totalDibayar) },
    { label: "Bunga efektif", value: m.bungaEfektifBulanan === null ? "—" : `${formatPercent(m.bungaEfektifBulanan)}/bulan` },
    { label: "Setara tahunan", value: m.bungaEfektifTahunan === null ? "—" : `${formatPercent(m.bungaEfektifTahunan)}/tahun` },
    { label: "Cicilan terakhir", value: formatMonth(m.bulanTerakhir) },
  ];
  return (
    <div className="space-y-4">
      <section aria-labelledby={`biaya-${loan.id}`} className={hero ? "insight-surface rounded-2xl border border-white/10 p-5 text-white" : "rounded-2xl bg-surface-2 p-4"}>
        <h3 id={`biaya-${loan.id}`} className={hero ? "text-xs font-semibold uppercase tracking-wider text-white/90" : "text-xs font-medium uppercase tracking-wider text-muted"}>
          Biaya pinjaman
        </h3>
        <p className={hero ? "mt-2 text-4xl font-light leading-none tracking-tight tabular-nums" : "mt-1 text-3xl font-semibold tabular-nums"}>{formatRupiah(m.biayaPinjaman)}</p>
        <p className={hero ? "mt-3 text-sm text-white/90" : "mt-1 text-sm text-muted"}>
          Membayar {formatRupiah(m.totalDibayar)} untuk dana cair {formatRupiah(loan.cair)}.
        </p>
      </section>
      <dl className="grid grid-cols-2 gap-x-4 gap-y-3 text-sm">
        {rows.map((r) => (
          <div key={r.label}>
            <dt className="text-muted">{r.label}</dt>
            <dd className="font-semibold tabular-nums">{r.value}</dd>
          </div>
        ))}
      </dl>
      {loan.tipe === "pribadi" ? <p className="text-xs text-muted">Pinjaman pribadi tidak punya jadwal cicilan tetap, jadi bunga efektif tidak dihitung.</p> : null}
    </div>
  );
}
