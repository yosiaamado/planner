import { CircleCheck } from "lucide-react";
import Link from "next/link";
import { BillStatusBadge } from "@/components/ui/badge";
import { Card, CardAction, CardHeader } from "@/components/ui/card";
import { RoundCheck } from "@/components/ui/round-check";
import type { BillItem } from "@/lib/api/bills";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { PaidBills } from "./paid-bills";

function BillRow({ b, late = false, onPick, onMarkPaid }: { b: BillItem; late?: boolean; onPick: (bill: BillItem) => void; onMarkPaid: (bill: BillItem) => void }) {
  return (
    <li className="flex items-center gap-1 rounded-2xl transition-colors hover:bg-surface-2">
      <button
        type="button"
        onClick={() => onPick(b)}
        aria-label={`Catat pembayaran ${b.platformName}, ${late ? `${formatMonth(b.bulan)}, ` : ""}sisa ${formatRupiah(b.sisa)}`}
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
      <RoundCheck size="md" tone={b.status === "sebagian" ? "sebagian" : "belum"} checked={false} label={`Tandai lunas ${b.platformName}${late ? ` ${formatMonth(b.bulan)}` : ""}`} onCheckedChange={() => onMarkPaid(b)} className="mr-1" />
    </li>
  );
}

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

      {d.tunggakan.length > 0 ? (
        <section aria-labelledby="tunggakan-title" className="mb-4 border-b border-border pb-3">
          <h3 id="tunggakan-title" className="text-sm font-semibold text-danger">
            Belum lunas dari {formatMonth(d.tunggakan[0].bulan)}
          </h3>
          <p className="mt-0.5 text-xs text-muted">Tetap dihitung di proyeksi sampai dibayar atau ditandai lunas.</p>
          <ul className="-mx-2 mt-1 space-y-1">
            {d.tunggakan.map((b) => (
              <BillRow key={b.platformId} b={b} late onPick={onPick} onMarkPaid={onMarkPaid} />
            ))}
          </ul>
        </section>
      ) : null}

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
            <BillRow key={b.platformId} b={b} onPick={onPick} onMarkPaid={onMarkPaid} />
          ))}
        </ul>
      )}
      {lunas > 0 ? <PaidBills bulan={d.currentMonth} count={lunas} /> : null}
    </Card>
  );
}
