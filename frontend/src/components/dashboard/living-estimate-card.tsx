import { Minus, TrendingDown, TrendingUp } from "lucide-react";
import { Badge, type Tone } from "@/components/ui/badge";
import { Card, CardHeader } from "@/components/ui/card";
import type { LivingEstimasi, LivingTren } from "@/lib/api/living-cost";
import { formatRupiah } from "@/lib/format";
import { monthLabelShort } from "@/lib/month";
import { cn } from "@/lib/utils";

const TREN: Record<LivingTren, { label: string; tone: Tone; Icon: typeof Minus }> = {
  naik: { label: "Naik", tone: "warning", Icon: TrendingUp },
  turun: { label: "Turun", tone: "success", Icon: TrendingDown },
  stabil: { label: "Stabil", tone: "neutral", Icon: Minus },
};

function Bars({ e }: { e: LivingEstimasi }) {
  const ceiling = Math.max(1, e.rencanaBulanIni, ...e.bulan.map((b) => b.realisasi));
  const planPct = (e.rencanaBulanIni / ceiling) * 100;
  const newest = e.bulan.length - 1;
  return (
    <div>
      <div className="relative h-24 border-b border-border">
        <span aria-hidden className="absolute inset-x-0 border-t border-dashed border-muted/60" style={{ bottom: `${planPct}%` }} />
        <ul aria-label="Realisasi biaya hidup per periode" className="flex h-full items-end gap-3">
        {e.bulan.map((b, i) => (
          <li key={b.bulan} className="flex h-full min-w-0 flex-1 flex-col justify-end" title={`${monthLabelShort(b.bulan)}: ${formatRupiah(b.realisasi)}`}>
            <span className="sr-only">
              {monthLabelShort(b.bulan)} {formatRupiah(b.realisasi)}
            </span>
            <span aria-hidden className={cn("block w-full rounded-t-md", i === newest ? "bg-accent" : "bg-surface-3")} style={{ height: `${Math.max(2, (b.realisasi / ceiling) * 100)}%` }} />
          </li>
        ))}
        </ul>
      </div>
      <ul aria-hidden className="mt-2 flex gap-3 text-xs text-muted">
        {e.bulan.map((b) => (
          <li key={b.bulan} className="min-w-0 flex-1 text-center">
            {monthLabelShort(b.bulan)}
          </li>
        ))}
      </ul>
      <p className="mt-2 flex items-center gap-2 text-xs text-muted">
        <span aria-hidden className="w-4 border-t border-dashed border-muted/60" />
        Rencana bulan ini {formatRupiah(e.rencanaBulanIni)}
      </p>
    </div>
  );
}

export function LivingEstimateCard({ estimasi, index }: { estimasi: LivingEstimasi | null; index: number }) {
  const tren = estimasi ? TREN[estimasi.tren] : null;
  const diff = estimasi ? estimasi.selisihVsRencana : 0;
  return (
    <Card index={index} aria-labelledby="estimate-title" className="lg:col-span-5">
      <CardHeader title="Estimasi biaya hidup" titleId="estimate-title" />
      {!estimasi || !tren ? (
        <p className="py-6 text-center text-sm text-muted">Belum cukup data biaya hidup.</p>
      ) : (
        <div className="space-y-5">
          <div>
            <p className="text-sm font-medium text-muted">Rata-rata {estimasi.jumlahBulan} bulan terakhir</p>
            <div className="mt-2 flex flex-wrap items-center gap-x-3 gap-y-2">
              <p className="text-4xl font-light tracking-tight tabular-nums">{formatRupiah(estimasi.rataRata)}</p>
              <Badge tone={tren.tone}>
                <tren.Icon className="size-3.5" aria-hidden />
                {tren.label}
              </Badge>
            </div>
            <p className="mt-2 text-sm text-muted tabular-nums">
              vs rencana bulan ini: {diff === 0 ? "sama" : `${formatRupiah(Math.abs(diff))} ${diff > 0 ? "di bawah" : "di atas"}`}
            </p>
            {estimasi.jumlahBulan < 3 ? <p className="mt-1 text-xs text-muted">Baru {estimasi.jumlahBulan} periode yang punya data.</p> : null}
          </div>
          <Bars e={estimasi} />
        </div>
      )}
    </Card>
  );
}
