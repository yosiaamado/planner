import { Card, CardAction, CardHeader } from "@/components/ui/card";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { monthsBetween } from "./month-status";

export function DebtFreeCard({ d, index }: { d: Dashboard; index: number }) {
  const { bulanTerakhir, sisaCicilanBulanIni, sisaCicilanSetelahBulanIni } = d.bebasUtang;
  const sisaTotal = sisaCicilanBulanIni + sisaCicilanSetelahBulanIni;
  const thisMonthPct = sisaTotal > 0 ? Math.round((sisaCicilanBulanIni / sisaTotal) * 100) : 0;
  const monthsLeft = bulanTerakhir ? Math.max(0, monthsBetween(d.currentMonth, bulanTerakhir)) : 0;

  return (
    <Card index={index} aria-labelledby="debt-title" className="lg:col-span-5">
      <CardHeader title="Kapan bebas utang" titleId="debt-title" action={<CardAction href="/pinjaman" label="Buka daftar pinjaman" />} />
      <p className="text-3xl font-light tracking-tight">{bulanTerakhir ? formatMonth(bulanTerakhir) : "Tidak ada cicilan"}</p>
      <p className="mt-1 text-sm text-muted">
        {bulanTerakhir ? `Cicilan terakhir yang direncanakan, ${monthsLeft} bulan lagi.` : "Belum ada cicilan terjadwal."}
      </p>
      {sisaTotal > 0 ? (
        <>
          <div
            role="img"
            aria-label={`Sisa cicilan ${formatRupiah(sisaTotal)}: ${thisMonthPct}% jatuh tempo bulan ini`}
            className="mt-5 flex h-1.5 gap-1 overflow-hidden rounded-full"
          >
            <span className="rounded-full bg-accent" style={{ width: `${thisMonthPct}%` }} />
            <span className="flex-1 rounded-full bg-surface-3" />
          </div>
          <dl className="mt-3 grid grid-cols-2 gap-4 text-sm">
            <div>
              <dt className="flex items-center gap-2 text-muted">
                <span aria-hidden className="size-2 rounded-full bg-accent" />
                {d.tunggakan.some((b) => b.jenis === "cicilan_utang") ? "Bulan ini dan tunggakan" : "Sisa cicilan bulan ini"}
              </dt>
              <dd className="mt-0.5 font-medium tabular-nums">{formatRupiah(sisaCicilanBulanIni)}</dd>
            </div>
            <div>
              <dt className="flex items-center gap-2 text-muted">
                <span aria-hidden className="size-2 rounded-full bg-surface-3" />
                Setelah bulan ini
              </dt>
              <dd className="mt-0.5 font-medium tabular-nums">{formatRupiah(sisaCicilanSetelahBulanIni)}</dd>
            </div>
          </dl>
        </>
      ) : null}
    </Card>
  );
}
