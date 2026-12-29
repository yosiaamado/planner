"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import { useDailyEntries, useDailyOverview, type DailyKind } from "@/lib/api/daily";
import { useSettings } from "@/lib/api/settings";
import { budgetPeriod } from "@/lib/budget-month";
import { formatMonth } from "@/lib/format";
import { todayJakarta } from "@/lib/month";
import { DayList } from "./day-list";
import { EntrySheet } from "./entry-sheet";
import { MonthNav, useBulanParam } from "./month-nav";
import { SisaHeader } from "./sisa-header";

export function DailyHome() {
  const { bulan, current, setBulan, ready } = useBulanParam();
  const isCurrent = bulan === current;
  const batas = useSettings().data?.tanggalBatasGaji;
  // The 1st belongs to this budget month unless payday is the 1st itself.
  const firstDayOf = (m: string) => (batas === 1 ? budgetPeriod(m, batas).mulai : `${m}-01`);

  const overview = useDailyOverview(bulan, ready);
  const entries = useDailyEntries(bulan, {}, ready);

  const [sheet, setSheet] = useState<{ open: boolean; kind: DailyKind }>({ open: false, kind: "expense" });
  const openAdd = (kind: DailyKind) => setSheet({ open: true, kind });

  function retry() {
    void overview.refetch();
    void entries.refetch();
  }

  const days = entries.data?.days ?? [];

  return (
    <div className="flex flex-col gap-3 lg:grid lg:grid-cols-[22rem_minmax(0,1fr)] lg:items-start lg:gap-6">
      <div className="contents lg:sticky lg:top-28 lg:block lg:space-y-3">
        <h1 className="sr-only">Daily Budget</h1>
        <MonthNav bulan={bulan} current={current} onChange={setBulan} />

        {overview.isPending ? (
          <Skeleton className="h-36 rounded-3xl" />
        ) : overview.isError ? (
          <StatePanel kind="error" title="Sisa budget tidak dapat dimuat" description="Periksa koneksi Anda, lalu coba lagi.">
            <Button variant="secondary" onClick={retry}>
              Coba lagi
            </Button>
          </StatePanel>
        ) : (
          <SisaHeader overview={overview.data} className="sticky top-[5rem] z-30 lg:static" />
        )}

        <div className="hidden gap-2 lg:flex">
          <Button className="flex-1" onClick={() => openAdd("expense")}>
            <Plus className="size-4" aria-hidden />
            Pengeluaran
          </Button>
          <Button variant="secondary" className="flex-1" onClick={() => openAdd("income")}>
            <Plus className="size-4" aria-hidden />
            Pemasukan
          </Button>
        </div>
      </div>

      <section aria-label={`Catatan ${formatMonth(bulan)}`} className="min-w-0 space-y-3">
        <h2 className="px-1 text-sm font-semibold text-muted">Catatan {formatMonth(bulan)}</h2>
        {entries.isPending ? (
          <div className="space-y-3" aria-busy>
            <Skeleton className="h-40 rounded-3xl" />
            <Skeleton className="h-28 rounded-3xl" />
          </div>
        ) : entries.isError ? (
          <StatePanel kind="error" title="Catatan tidak dapat dimuat" description="Periksa koneksi Anda, lalu coba lagi.">
            <Button variant="secondary" onClick={retry}>
              Coba lagi
            </Button>
          </StatePanel>
        ) : days.length === 0 ? (
          <StatePanel
            kind="empty"
            title={isCurrent ? "Belum ada catatan bulan ini" : `Tidak ada catatan di ${formatMonth(bulan)}`}
            description={isCurrent ? "Catat pengeluaran pertamamu. Cukup nominal dan kategori, tidak sampai 5 detik." : "Bulan ini kosong. Tambahkan catatan jika ada yang terlewat."}
          >
            <Button onClick={() => openAdd("expense")}>
              <Plus className="size-4" aria-hidden />
              Catat pengeluaran
            </Button>
          </StatePanel>
        ) : (
          <>
            <DayList days={days} today={overview.data?.today ?? (isCurrent ? todayJakarta() : undefined)} />
            {entries.data?.truncated ? <p className="px-1 text-xs text-muted">Menampilkan 2.000 catatan terbaru bulan ini.</p> : null}
          </>
        )}
      </section>

      <EntrySheet
        open={sheet.open}
        onOpenChange={(open) => setSheet((s) => ({ ...s, open }))}
        defaultKind={sheet.kind}
        defaultTanggal={isCurrent ? undefined : firstDayOf(bulan)}
      />
    </div>
  );
}
