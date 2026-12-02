import { Sparkles } from "lucide-react";
import { Card } from "@/components/ui/card";
import type { Dashboard } from "@/lib/api/dashboard";
import { formatRupiah } from "@/lib/format";
import { formatMonth as fm } from "@/lib/month";
import { cn } from "@/lib/utils";
import { statusOf } from "./month-status";

function Chip({ children }: { children: React.ReactNode }) {
  return <span className="mx-0.5 inline-block rounded-full bg-black/25 px-3 py-0.5 font-semibold tabular-nums">{children}</span>;
}

const STRIP: Record<ReturnType<typeof statusOf>, string> = {
  aman: "bg-white/85",
  di_bawah_buffer: "bg-amber-200",
  minus: "bg-orange-300",
};

export function InsightCard({ d, index }: { d: Dashboard; index: number }) {
  const minus = d.peringatan.find((p) => p.level === "minus");
  const warn = minus ?? d.peringatan.find((p) => p.level === "buffer");

  let label = "Aman";
  let plain: string;
  let visible: React.ReactNode;
  if (!warn) {
    plain = `Saldo 13 bulan ke depan aman di atas buffer. Ruang aman sampai akhir proyeksi ${formatRupiah(d.tabunganAman.akhirProyeksi)}`;
    visible = (
      <>
        <span>Saldo 13 bulan ke depan aman di atas buffer.</span> <span>Ruang aman</span> <Chip>{formatRupiah(d.tabunganAman.akhirProyeksi)}</Chip>
      </>
    );
  } else if (warn.level === "minus") {
    label = "MINUS";
    plain = `${fm(warn.bulan)} diproyeksikan minus ${formatRupiah(Math.abs(warn.saldo))}`;
    visible = (
      <>
        <span>{fm(warn.bulan)}</span> <span>diproyeksikan minus</span> <Chip>{formatRupiah(Math.abs(warn.saldo))}</Chip>
      </>
    );
  } else {
    label = "Di bawah buffer";
    plain = `${fm(warn.bulan)} diproyeksikan di bawah buffer, saldo ${formatRupiah(warn.saldo)}`;
    visible = (
      <>
        <span>{fm(warn.bulan)}</span> <span>diproyeksikan di bawah buffer, saldo</span> <Chip>{formatRupiah(warn.saldo)}</Chip>
      </>
    );
  }

  return (
    <Card
      tone="insight"
      index={index}
      role={warn ? "alert" : "status"}
      className="flex min-h-60 flex-col justify-between gap-6 lg:col-span-4 lg:row-span-2"
    >
      <div className="flex items-center justify-between gap-3">
        <span className="inline-flex items-center gap-1.5 rounded-full bg-white/15 px-3 py-1 text-xs font-semibold">
          <Sparkles className="size-3.5" aria-hidden />
          Insight
        </span>
        <span className="rounded-full bg-white/15 px-3 py-1 text-xs font-semibold uppercase tracking-wider">{label}</span>
      </div>
      <div>
        <p className="sr-only">{plain}</p>
        <p aria-hidden className="text-balance text-[1.65rem] font-medium leading-snug tracking-tight">
          {visible}
        </p>
      </div>
      <div aria-hidden>
        <div className="flex gap-1">
          {d.proyeksi.map((p) => (
            <span key={p.bulan} className={cn("h-2.5 flex-1 rounded-full", STRIP[statusOf(p.saldo, d.bufferMinimum)])} />
          ))}
        </div>
        <p className="mt-2 text-xs text-white/90">Satu segmen satu bulan, {fm(d.proyeksi[0]?.bulan ?? d.currentMonth)} sampai {fm(d.proyeksi.at(-1)?.bulan ?? d.currentMonth)}</p>
      </div>
    </Card>
  );
}
