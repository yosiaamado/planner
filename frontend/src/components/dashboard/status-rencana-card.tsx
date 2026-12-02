import { Card, CardAction, CardHeader } from "@/components/ui/card";
import { Donut } from "@/components/ui/chart-kit";
import type { Dashboard, StatusRencanaLevel } from "@/lib/api/dashboard";
import { formatRupiah } from "@/lib/format";
import { formatDateShort, formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";

export const LEVELS: { level: StatusRencanaLevel; label: string; color: string; text: string; bar: string }[] = [
  { level: "sangat_on_track", label: "Sangat on track", color: "var(--success)", text: "text-success", bar: "bg-success" },
  { level: "on_track", label: "On track", color: "var(--accent)", text: "text-accent-text", bar: "bg-accent" },
  { level: "waspada", label: "Waspada", color: "var(--warning)", text: "text-warning", bar: "bg-warning" },
  { level: "melenceng", label: "Melenceng", color: "var(--danger)", text: "text-danger", bar: "bg-danger" },
  { level: "keluar_jalur", label: "Keluar jalur", color: "var(--danger)", text: "text-danger", bar: "bg-danger" },
];

function signedPercent(n: number) {
  const text = new Intl.NumberFormat("id-ID", { minimumFractionDigits: 1, maximumFractionDigits: 1 }).format(Math.abs(n));
  return `${n > 0 ? "+" : n < 0 ? "-" : ""}${text}%`;
}

export function StatusRencanaCard({ d, index }: { d: Dashboard; index: number }) {
  const s = d.statusRencana;
  const active = s ? LEVELS.findIndex((l) => l.level === s.level) : -1;
  const current = active >= 0 ? LEVELS[active] : null;

  return (
    <Card index={index} aria-labelledby="status-rencana-title" className="lg:col-span-6">
      <CardHeader title="Status rencana" titleId="status-rencana-title" eyebrow={formatMonth(d.currentMonth)} action={<CardAction href="/rencana" label="Buka rencana" />} />
      {!s || !current ? (
        <p className="py-6 text-center text-sm text-muted">Rencana belum dimulai</p>
      ) : (
        <div className="space-y-4">
          <div className="flex items-center gap-4">
            <Donut
              size={120}
              thickness={14}
              gap={4}
              data={LEVELS.map((l, i) => ({ key: l.level, value: 1, color: i === active ? l.color : "var(--surface-3)" }))}
            >
              <span className="sr-only">Tingkat {active + 1} dari 5</span>
              <span aria-hidden className="text-2xl font-light tabular-nums">
                {active + 1}/5
              </span>
            </Donut>
            <div className="min-w-0">
              <p className={cn("text-xl font-semibold tracking-tight", current.text)}>{current.label}</p>
              <p className="mt-1 text-sm text-muted tabular-nums">{signedPercent(s.persen)} dari rencana keluar bulan ini</p>
              <p className="mt-1 text-xs text-muted tabular-nums">
                Aset {formatRupiah(s.asetProyeksi)} · rencana {formatRupiah(s.asetRencana)}
              </p>
            </div>
          </div>
          <ol aria-label="Tingkat status rencana" className="flex gap-1">
            {LEVELS.map((l, i) => (
              <li key={l.level} aria-current={i === active ? "true" : undefined} data-active={i === active} className={cn("h-2 flex-1 rounded-full", i === active ? l.bar : "bg-surface-3")}>
                <span className="sr-only">{l.label}</span>
              </li>
            ))}
          </ol>
          {s.terlambat.length > 0 ? (
            <div className="border-t border-border pt-4">
              <h3 className="text-xs font-medium uppercase tracking-wider text-muted">Lewat jatuh tempo</h3>
              <ul className="mt-2 space-y-2">
                {s.terlambat.map((t) => (
                  <li key={t.platformId} className="flex items-baseline justify-between gap-3 text-sm">
                    <span className="min-w-0 truncate">
                      {t.name} · sisa {formatRupiah(t.sisa)}
                    </span>
                    <span className="shrink-0 text-xs text-muted tabular-nums">{formatDateShort(t.jatuhTempo)}</span>
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
        </div>
      )}
    </Card>
  );
}
