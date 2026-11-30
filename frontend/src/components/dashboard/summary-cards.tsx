import { CircleCheck, TriangleAlert } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Money } from "@/components/ui/money";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatDateShort, formatMonth as fm } from "@/lib/month";
import { formatRupiah } from "@/lib/format";
import { cn } from "@/lib/utils";

export function WarningCard({ peringatan }: { peringatan: Dashboard["peringatan"] }) {
  const minus = peringatan.find((p) => p.level === "minus");
  const warn = minus ?? peringatan.find((p) => p.level === "buffer");
  if (!warn) {
    return (
      <div className="flex items-center gap-3 rounded-2xl border border-border bg-success-soft px-4 py-3 text-success">
        <CircleCheck className="size-5 shrink-0" aria-hidden />
        <p className="text-sm font-medium">Saldo 12 bulan ke depan aman di atas buffer.</p>
      </div>
    );
  }
  const isMinus = warn.level === "minus";
  return (
    <div role="alert" className={cn("flex items-start gap-3 rounded-2xl px-4 py-3.5", isMinus ? "bg-danger-soft text-danger" : "bg-warning-soft text-warning")}>
      <TriangleAlert className="mt-0.5 size-5 shrink-0" aria-hidden />
      <div className="min-w-0 space-y-1">
        <p className="text-xs font-semibold uppercase tracking-wider">{isMinus ? "MINUS" : "Di bawah buffer"}</p>
        <p className="text-base font-semibold leading-snug">
          {isMinus
            ? `${fm(warn.bulan)} diproyeksikan minus ${formatRupiah(Math.abs(warn.saldo))}`
            : `${fm(warn.bulan)} diproyeksikan di bawah buffer, saldo ${formatRupiah(warn.saldo)}`}
        </p>
      </div>
    </div>
  );
}

export function BalanceHero({ d }: { d: Dashboard }) {
  const negative = d.saldoSekarang < 0;
  return (
    <section aria-labelledby="hero-title" className="rounded-2xl bg-accent p-5 text-accent-fg sm:p-6">
      <div className="flex items-center justify-between gap-3">
        <h2 id="hero-title" className="text-xs font-semibold uppercase tracking-wider opacity-90">
          Saldo sekarang
        </h2>
        {negative ? <Badge tone="danger">MINUS</Badge> : null}
      </div>
      <p className="mt-2 text-4xl font-semibold tabular-nums tracking-tight sm:text-5xl">{formatRupiah(d.saldoSekarang)}</p>
      <p className="mt-1 text-sm opacity-90">Posisi kas per {formatDateShort(d.today)}, dari saldo awal dan transaksi tercatat.</p>
      <dl className="mt-5 grid grid-cols-2 gap-4 border-t border-current/25 pt-4">
        <div>
          <dt className="text-xs opacity-90">Tabungan aman bulan ini</dt>
          <dd className="mt-0.5 text-lg font-semibold tabular-nums">{formatRupiah(d.tabunganAman.bulanIni)}</dd>
        </div>
        <div>
          <dt className="text-xs opacity-90">Sampai akhir proyeksi</dt>
          <dd className="mt-0.5 text-lg font-semibold tabular-nums">{formatRupiah(d.tabunganAman.akhirProyeksi)}</dd>
        </div>
      </dl>
    </section>
  );
}

export function MonthSummaryCard({ d }: { d: Dashboard }) {
  const rows: { label: string; key: "masuk" | "keluar" | "sisa" }[] = [
    { label: "Masuk", key: "masuk" },
    { label: "Keluar", key: "keluar" },
    { label: "Sisa", key: "sisa" },
  ];
  return (
    <section aria-labelledby="month-title" className="rounded-2xl border border-border bg-surface p-5">
      <p className="text-xs font-medium uppercase tracking-wider text-muted">{fm(d.currentMonth)}</p>
      <h2 id="month-title" className="text-base font-semibold">
        Bulan ini
      </h2>
      <table className="mt-3 w-full text-sm">
        <thead>
          <tr className="text-xs text-muted">
            <th scope="col" className="py-1.5 text-left font-medium">
              <span className="sr-only">Baris</span>
            </th>
            <th scope="col" className="py-1.5 text-right font-medium">
              Rencana
            </th>
            <th scope="col" className="py-1.5 text-right font-medium">
              Realisasi
            </th>
          </tr>
        </thead>
        <tbody className="divide-y divide-border">
          {rows.map((r) => (
            <tr key={r.key} className={r.key === "sisa" ? "font-semibold" : undefined}>
              <th scope="row" className="py-2.5 text-left font-medium text-muted">
                {r.label}
              </th>
              <td className="py-2.5 text-right">
                <Money value={d.bulanIni.rencana[r.key]} />
              </td>
              <td className="py-2.5 text-right">
                <Money value={d.bulanIni.realisasi[r.key]} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  );
}

export function DebtFreeCard({ d }: { d: Dashboard }) {
  const { bulanTerakhir, sisaCicilanBulanIni, sisaCicilanSetelahBulanIni } = d.bebasUtang;
  return (
    <section aria-labelledby="debt-title" className="rounded-2xl border border-border bg-surface p-5">
      <h2 id="debt-title" className="text-xs font-medium uppercase tracking-wider text-muted">
        Bebas utang
      </h2>
      <p className="mt-1 text-2xl font-semibold">{bulanTerakhir ? fm(bulanTerakhir) : "Tidak ada cicilan"}</p>
      <p className="text-sm text-muted">{bulanTerakhir ? "Bulan cicilan terakhir yang direncanakan." : "Belum ada cicilan terjadwal."}</p>
      <dl className="mt-4 space-y-2 text-sm">
        <div className="flex items-baseline justify-between gap-3">
          <dt className="text-muted">Sisa cicilan bulan ini</dt>
          <dd className="font-semibold tabular-nums">{formatRupiah(sisaCicilanBulanIni)}</dd>
        </div>
        <div className="flex items-baseline justify-between gap-3">
          <dt className="text-muted">Setelah bulan ini</dt>
          <dd className="font-semibold tabular-nums">{formatRupiah(sisaCicilanSetelahBulanIni)}</dd>
        </div>
      </dl>
    </section>
  );
}
