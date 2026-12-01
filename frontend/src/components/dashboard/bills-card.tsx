import { CircleCheck } from "lucide-react";
import Link from "next/link";
import { BillStatusBadge } from "@/components/ui/badge";
import { Card, CardAction, CardHeader } from "@/components/ui/card";
import { IconButton } from "@/components/ui/icon-button";
import type { BillItem } from "@/lib/api/bills";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { PaidBills } from "./paid-bills";

export function BillsCard({
  d,
  index,
  onPick,
  onMarkPaid,
}: {
  d: Dashboard;
  index: number;
  onPick: (bill: BillItem) => void;
  onMarkPaid: (bill: BillItem) => void;
}) {
  const open = d.tagihanBelumLunas.filter((b) => b.status === "belum_bayar" || b.status === "sebagian");
  const { total, lunas } = d.tagihan;

  return (
    <Card index={index} aria-labelledby="bills-title" className="lg:col-span-7 lg:row-span-2">
      <CardHeader
        title={`Tagihan ${formatMonth(d.currentMonth)}`}
        titleId="bills-title"
        eyebrow={total > 0 ? `${open.length} belum lunas` : undefined}
        action={<CardAction href="/catat" label="Buka catatan transaksi" />}
      />

      {total === 0 ? (
        <p className="text-sm text-muted">
          Belum ada tagihan terjadwal bulan ini. Isi rencana di tab{" "}
          <Link href="/rencana" className="font-medium text-accent-text underline underline-offset-2">
            Rencana
          </Link>
          .
        </p>
      ) : open.length === 0 ? (
        <p className="flex items-center gap-2 text-sm font-medium text-success">
          <CircleCheck className="size-5" aria-hidden />
          Semua tagihan bulan ini sudah lunas.
        </p>
      ) : (
        <ul className="-mx-2 space-y-1">
          {open.map((b) => (
            <li key={b.platformId} className="flex items-center gap-1 rounded-2xl transition-colors hover:bg-surface-2">
              <button
                type="button"
                onClick={() => onPick(b)}
                aria-label={`Catat pembayaran ${b.platformName}, sisa ${formatRupiah(b.sisa)}`}
                className="flex min-h-16 min-w-0 flex-1 items-center gap-3 rounded-2xl px-2 py-2 text-left"
              >
                <span aria-hidden className="flex size-10 shrink-0 items-center justify-center rounded-full bg-accent-soft text-sm font-semibold text-accent-text">
                  {b.platformName.charAt(0).toUpperCase()}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate font-medium">{b.platformName}</span>
                  <span className="mt-1 block">
                    <BillStatusBadge status={b.status} />
                  </span>
                </span>
                <span className="text-right">
                  <span className="block font-semibold tabular-nums">{formatRupiah(b.sisa)}</span>
                  {b.status === "sebagian" ? <span className="block text-xs text-muted">dari {formatRupiah(b.rencana)}</span> : null}
                </span>
              </button>
              <IconButton variant="ghost" label={`Tandai lunas ${b.platformName}`} onClick={() => onMarkPaid(b)} className="mr-1">
                <CircleCheck className="size-5" aria-hidden />
              </IconButton>
            </li>
          ))}
        </ul>
      )}
      {lunas > 0 ? <PaidBills bulan={d.currentMonth} count={lunas} /> : null}
    </Card>
  );
}
