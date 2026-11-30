import { ChevronRight, CircleCheck } from "lucide-react";
import Link from "next/link";
import { Button } from "@/components/ui/button";
import { BillStatusBadge } from "@/components/ui/badge";
import type { BillItem } from "@/lib/api/bills";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { PaidBills } from "./paid-bills";

export function BillsCard({ d, onPick, onMarkPaid }: { d: Dashboard; onPick: (bill: BillItem) => void; onMarkPaid: (bill: BillItem) => void }) {
  const open = d.tagihanBelumLunas.filter((b) => b.status === "belum_bayar" || b.status === "sebagian");
  const { total, lunas } = d.tagihan;
  const pct = total > 0 ? Math.round((lunas / total) * 100) : 0;

  return (
    <section aria-labelledby="bills-title" className="rounded-2xl border border-border bg-surface p-5">
      <div className="flex items-baseline justify-between gap-3">
        <h2 id="bills-title" className="text-base font-semibold">
          Tagihan {formatMonth(d.currentMonth)}
        </h2>
        <p className="text-sm font-medium tabular-nums text-muted">
          {lunas} dari {total} lunas
        </p>
      </div>
      <div
        role="progressbar"
        aria-label="Tagihan lunas"
        aria-valuemin={0}
        aria-valuemax={total}
        aria-valuenow={lunas}
        className="mt-3 h-2 overflow-hidden rounded-full bg-surface-2"
      >
        <div className="h-full rounded-full bg-accent transition-[width] duration-300" style={{ width: `${pct}%` }} />
      </div>

      {total === 0 ? (
        <p className="mt-4 text-sm text-muted">
          Belum ada tagihan terjadwal bulan ini. Isi rencana di tab <Link href="/rencana" className="font-medium text-accent-text underline underline-offset-2">Rencana</Link>.
        </p>
      ) : open.length === 0 ? (
        <p className="mt-4 flex items-center gap-2 text-sm font-medium text-success">
          <CircleCheck className="size-5" aria-hidden />
          Semua tagihan bulan ini sudah lunas.
        </p>
      ) : (
        <>
          <h3 className="mb-1 mt-4 text-xs font-medium uppercase tracking-wider text-muted">Belum lunas</h3>
          <ul className="-mx-2 divide-y divide-border">
            {open.map((b) => (
              <li key={b.platformId} className="flex items-center gap-1">
                <button
                  type="button"
                  onClick={() => onPick(b)}
                  aria-label={`Catat pembayaran ${b.platformName}, sisa ${formatRupiah(b.sisa)}`}
                  className="flex min-h-14 min-w-0 flex-1 items-center gap-3 rounded-lg px-2 py-2 text-left transition-colors hover:bg-surface-2"
                >
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-medium">{b.platformName}</span>
                    <span className="mt-0.5 block">
                      <BillStatusBadge status={b.status} />
                    </span>
                  </span>
                  <span className="text-right">
                    <span className="block font-semibold tabular-nums">{formatRupiah(b.sisa)}</span>
                    {b.status === "sebagian" ? <span className="block text-xs text-muted">dari {formatRupiah(b.rencana)}</span> : null}
                  </span>
                  <ChevronRight className="size-4 shrink-0 text-muted" aria-hidden />
                </button>
                <Button variant="ghost" className="shrink-0 px-3" aria-label={`Tandai lunas ${b.platformName}`} onClick={() => onMarkPaid(b)}>
                  <CircleCheck className="size-4" aria-hidden />
                  <span className="hidden sm:inline">Tandai lunas</span>
                </Button>
              </li>
            ))}
          </ul>
        </>
      )}
      {lunas > 0 ? <PaidBills bulan={d.currentMonth} count={lunas} /> : null}
    </section>
  );
}
