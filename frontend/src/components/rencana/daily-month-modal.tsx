"use client";

import { ExternalLink, Pencil, RefreshCw } from "lucide-react";
import Link from "next/link";
import { Button } from "@/components/ui/button";
import { Money } from "@/components/ui/money";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { useDailyPlatformMonth, type PlatformMonth } from "@/lib/api/daily-reports";
import { formatMonth, weekdayMondayFirst } from "@/lib/month";
import type { CellTarget } from "./cell-editor-sheet";

const WEEKDAY_LONG = ["Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu", "Minggu"];
const MONTH_LONG = ["Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember"];

function dayLabel(tanggal: string) {
  const [, mo, d] = tanggal.split("-").map(Number);
  return `${WEEKDAY_LONG[weekdayMondayFirst(tanggal)]}, ${d} ${MONTH_LONG[mo - 1]}`;
}

export function DailyMonthModal({ target, onClose, onEditPlan }: { target: CellTarget | null; onClose: () => void; onEditPlan: (t: CellTarget) => void }) {
  return (
    <Sheet
      open={target !== null}
      onOpenChange={(o) => !o && onClose()}
      title={target ? `${target.name} · ${formatMonth(target.bulan)}` : "Daily Budget"}
      description="Catatan harian yang menjadi realisasi bulan ini."
    >
      {target ? <Body target={target} onEditPlan={() => onEditPlan(target)} /> : null}
    </Sheet>
  );
}

function Body({ target, onEditPlan }: { target: CellTarget; onEditPlan: () => void }) {
  const q = useDailyPlatformMonth(target.platformId, target.bulan);
  return (
    <div className="space-y-5">
      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat catatan harian" className="space-y-3">
          <Skeleton className="h-16" />
          <Skeleton className="h-24" />
          <Skeleton className="h-24" />
        </div>
      ) : q.isError ? (
        <div role="alert" className="space-y-3 rounded-xl bg-danger-soft p-4 text-danger">
          <p className="text-sm font-medium">Catatan harian belum bisa dimuat. {describeError(q.error)}</p>
          <Button variant="secondary" onClick={() => void q.refetch()} disabled={q.isFetching}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </div>
      ) : (
        <Content data={q.data} />
      )}
      <div className="flex flex-col gap-2 sm:flex-row">
        <Link
          href={`/daily?bulan=${target.bulan}`}
          className="inline-flex min-h-11 flex-1 items-center justify-center gap-2 rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg transition-[filter] hover:brightness-110"
        >
          <ExternalLink className="size-4" aria-hidden />
          Buka di Daily Budget
        </Link>
        <Button variant="secondary" onClick={onEditPlan} className="flex-1">
          <Pencil className="size-4" aria-hidden />
          Ubah rencana
        </Button>
      </div>
    </div>
  );
}

function Content({ data }: { data: PlatformMonth }) {
  const income = data.kind === "income";
  const sisa = data.rencana - data.realisasi;
  return (
    <>
      <dl className="grid grid-cols-3 gap-3 rounded-2xl bg-surface-2 p-4 text-sm">
        <Stat label="Rencana" value={data.rencana} />
        <Stat label="Realisasi" value={data.realisasi} />
        <Stat label={income ? "Kurang" : "Sisa"} value={income ? Math.max(0, sisa) : sisa} />
      </dl>
      {data.otherTotal > 0 ? (
        <p className="text-xs text-muted">
          Termasuk <Money value={data.otherTotal} /> dari transaksi non-harian (Tanpa kategori).
        </p>
      ) : null}

      {data.truncated ? <p className="text-xs text-muted">Menampilkan 2.000 catatan terbaru. Total di atas mencakup semua catatan bulan ini.</p> : null}

      {data.days.length === 0 ? (
        <p className="rounded-2xl border border-dashed border-border-strong p-5 text-center text-sm text-muted">
          Belum ada catatan harian di bulan ini. Catat lewat Daily Budget.
        </p>
      ) : (
        <>
          <section aria-labelledby="dm-kat">
            <h3 id="dm-kat" className="mb-1 text-xs font-semibold uppercase tracking-wider text-muted">
              Per kategori
            </h3>
            <ul className="divide-y divide-border">
              {data.categories.map((c) => (
                <li key={c.categoryId ?? "none"} className="flex min-h-11 items-center gap-3 py-2 text-sm">
                  <span aria-hidden className="size-2.5 shrink-0 rounded-full" style={{ backgroundColor: c.warna }} />
                  <span className="min-w-0 flex-1 truncate">
                    {c.name} <span className="text-xs text-muted">· {c.count} catatan</span>
                  </span>
                  <Money value={c.total} className="font-medium" />
                </li>
              ))}
            </ul>
          </section>
          <section aria-labelledby="dm-hari" className="space-y-3">
            <h3 id="dm-hari" className="text-xs font-semibold uppercase tracking-wider text-muted">
              Per hari
            </h3>
            {data.days.map((d) => (
              <div key={d.tanggal}>
                <div className="flex items-baseline justify-between gap-3 text-sm font-medium">
                  <h4>{dayLabel(d.tanggal)}</h4>
                  <Money value={d.total} />
                </div>
                <ul className="mt-1 divide-y divide-border rounded-2xl bg-surface-2 px-3">
                  {d.entries.map((e) => (
                    <li key={e.id} className="flex items-center gap-3 py-2.5 text-sm">
                      <span aria-hidden className="size-2.5 shrink-0 rounded-full" style={{ backgroundColor: e.categoryWarna }} />
                      <span className="min-w-0 flex-1">
                        <span className="block truncate">{e.categoryName}</span>
                        {e.catatan ? <span className="block truncate text-xs text-muted">{e.catatan}</span> : null}
                      </span>
                      <Money value={e.nominal} />
                    </li>
                  ))}
                </ul>
              </div>
            ))}
          </section>
        </>
      )}
    </>
  );
}

function Stat({ label, value }: { label: string; value: number }) {
  return (
    <div className="min-w-0">
      <dt className="text-xs text-muted">{label}</dt>
      <dd className="mt-0.5 font-semibold">
        <Money value={value} />
      </dd>
    </div>
  );
}
