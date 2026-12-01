"use client";

import { TriangleAlert } from "lucide-react";
import Link from "next/link";
import { useEffect, useState } from "react";
import type { DailyOverview } from "@/lib/api/daily";
import { formatMonth, formatRupiah } from "@/lib/format";
import { cn } from "@/lib/utils";

// Dark-on-accent surface in both themes, so white is always the contrast pair here.
const quiet = "text-white/85";

function useCondensed() {
  const [condensed, setCondensed] = useState(false);
  useEffect(() => {
    const onScroll = () => setCondensed(window.scrollY > 80);
    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, []);
  return condensed;
}

export function SisaHeader({ overview, className }: { overview: DailyOverview; className?: string }) {
  const condensed = useCondensed();
  const o = overview;
  const isCurrent = o.sisaHariIni !== null && o.jatahHariIni !== null;
  const noBudget = o.links.expense === null;

  const label = isCurrent ? "Sisa hari ini" : `Sisa ${formatMonth(o.bulan)}`;
  const main = isCurrent ? (o.sisaHariIni as number) : o.sisaBulanIni;
  const jatah = o.jatahHariIni ?? 0;
  const usedFraction = isCurrent ? (jatah > 0 ? o.spentToday / jatah : o.spentToday > 0 ? 1 : 0) : o.budget > 0 ? o.spent / o.budget : 0;
  const overToday = isCurrent && main < 0;
  const overMonth = o.overBudget;

  return (
    <section
        aria-label="Sisa budget"
        className={cn("insight-surface rounded-3xl border border-white/10 px-4 text-white shadow-card transition-[padding] duration-200 sm:px-5", condensed ? "py-3" : "py-4", className)}
      >
        <div className="flex items-end justify-between gap-3">
          <div className="min-w-0">
            <p className={cn("text-sm font-medium", quiet)}>{label}</p>
            <p className="truncate text-[2rem] font-semibold leading-tight tracking-tight tabular-nums">{formatRupiah(main)}</p>
          </div>
          <div className="shrink-0 pb-1 text-right">
            {o.sisaPerHari !== null ? (
              <>
                <p className="text-lg font-semibold leading-tight tabular-nums">{`${formatRupiah(o.sisaPerHari)}/hari`}</p>
                <p className={cn("text-xs", quiet)}>{o.remainingDays} hari lagi</p>
              </>
            ) : (
              <p className={cn("text-sm font-medium", quiet)}>Bulan selesai</p>
            )}
          </div>
        </div>

        <div
          role="progressbar"
          aria-label={isCurrent ? "Terpakai dari jatah hari ini" : "Terpakai dari budget bulan"}
          aria-valuemin={0}
          aria-valuemax={100}
          aria-valuenow={Math.min(100, Math.round(usedFraction * 100))}
          className="mt-3 h-2 overflow-hidden rounded-full bg-white/20"
        >
          <div className="h-full origin-left rounded-full bg-white transition-transform duration-500 ease-out" style={{ transform: `scaleX(${Math.min(1, usedFraction)})`, width: "100%" }} />
        </div>

        {overMonth || overToday ? (
          <p className="mt-2 inline-flex items-center gap-1.5 rounded-full bg-black/25 px-2.5 py-1 text-xs font-semibold">
            <TriangleAlert className="size-3.5" aria-hidden />
            {overMonth ? `Melebihi budget ${formatRupiah(o.spent - o.budget)}` : "Melebihi jatah hari ini"}
          </p>
        ) : null}

        {noBudget ? (
          <p className={cn("mt-2 text-xs", quiet)}>
            Belum ada platform pengeluaran harian.{" "}
            <Link href="/pengaturan" className="font-semibold text-white underline underline-offset-2">
              Atur di Pengaturan
            </Link>
          </p>
        ) : !condensed ? (
          <dl className={cn("mt-2 flex flex-wrap justify-between gap-x-4 gap-y-0.5 text-xs", quiet)}>
            <div className="flex gap-1">
              <dt>Sisa bulan ini</dt>
              <dd className="font-semibold tabular-nums text-white">{formatRupiah(o.sisaBulanIni)}</dd>
            </div>
            <div className="flex gap-1">
              <dt>Budget</dt>
              <dd className="font-semibold tabular-nums text-white">{formatRupiah(o.budget)}</dd>
            </div>
          </dl>
        ) : null}
    </section>
  );
}
