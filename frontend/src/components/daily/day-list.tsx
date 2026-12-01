"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Sheet } from "@/components/ui/sheet";
import { restoreDailyEntry, useDeleteDailyEntry, type DailyDay, type DailyEntry } from "@/lib/api/daily";
import { describeError } from "@/lib/api/errors";
import type { DateStr } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { MONTH_NAMES_ID } from "@/lib/month";
import { EntrySheet } from "./entry-sheet";
import { SwipeRow } from "./swipe-row";

const WEEKDAY_LONG = ["Minggu", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu"];

export function formatDayLong(d: DateStr): string {
  const [y, m, day] = d.split("-").map(Number);
  const weekday = new Date(Date.UTC(y, m - 1, day)).getUTCDay();
  return `${WEEKDAY_LONG[weekday]}, ${day} ${MONTH_NAMES_ID[m - 1]}`;
}

export function formatDayShort(d: DateStr): string {
  const [y, m, day] = d.split("-").map(Number);
  const weekday = new Date(Date.UTC(y, m - 1, day)).getUTCDay();
  return `${WEEKDAY_LONG[weekday].slice(0, 3)}, ${day} ${MONTH_NAMES_ID[m - 1].slice(0, 3)}`;
}

export function DayList({ days, today }: { days: DailyDay[]; today?: DateStr }) {
  const [openId, setOpenId] = useState<string | null>(null);
  const [editing, setEditing] = useState<DailyEntry | null>(null);
  const [deleting, setDeleting] = useState<DailyEntry | null>(null);
  const [deleteError, setDeleteError] = useState<string | null>(null);
  const del = useDeleteDailyEntry();
  const qc = useQueryClient();
  // Keeps the sheet title/body stable while it animates closed (editing is already null by then).
  const [lastEditing, setLastEditing] = useState<DailyEntry | null>(null);
  if (editing && editing !== lastEditing) setLastEditing(editing);

  function confirmDelete(entry: DailyEntry) {
    setDeleteError(null);
    del.mutate(entry.id, {
      onSuccess: () => {
        setDeleting(null);
        toast.success("Catatan dihapus", {
          action: {
            label: "Urungkan",
            onClick: () => {
              restoreDailyEntry(qc, { tanggal: entry.tanggal, nominal: entry.nominal, categoryId: entry.categoryId, catatan: entry.catatan }).catch((e: unknown) =>
                toast.error(describeError(e)),
              );
            },
          },
        });
      },
      onError: (e) => setDeleteError(describeError(e)),
    });
  }

  return (
    <>
      <ul className="space-y-3">
        {days.map((day) => (
          <li key={day.tanggal}>
            <Card as="div" className="overflow-hidden p-0 sm:p-0">
              <div className="flex items-baseline justify-between gap-3 border-b border-border px-4 py-2.5">
                <h3 className="flex min-w-0 items-baseline gap-2 text-sm font-semibold">
                  <span className="hidden truncate sm:inline">{formatDayLong(day.tanggal)}</span>
                  <span aria-hidden className="shrink-0 sm:hidden">
                    {formatDayShort(day.tanggal)}
                  </span>
                  <span className="sr-only sm:hidden">{formatDayLong(day.tanggal)}</span>
                  {day.tanggal === today ? <span className="rounded-full bg-accent-soft px-2 py-0.5 text-xs font-semibold text-accent-text">Hari ini</span> : null}
                </h3>
                <p className="shrink-0 text-sm tabular-nums text-muted">
                  {day.income > 0 ? <span className="mr-2 text-success">+{formatRupiah(day.income)}</span> : null}
                  {day.expense > 0 ? <span>-{formatRupiah(day.expense)}</span> : null}
                </p>
              </div>
              <ul className="divide-y divide-border">
                {day.entries.map((entry) => (
                  <li key={entry.id}>
                    <SwipeRow
                      entry={entry}
                      open={openId === entry.id}
                      onOpenChange={(o) => setOpenId((cur) => (o ? entry.id : cur === entry.id ? null : cur))}
                      onEdit={() => setEditing(entry)}
                      onDelete={() => {
                        setDeleteError(null);
                        setDeleting(entry);
                      }}
                    />
                  </li>
                ))}
              </ul>
            </Card>
          </li>
        ))}
      </ul>

      <EntrySheet open={editing !== null} onOpenChange={(o) => !o && setEditing(null)} entry={(editing ?? lastEditing) ?? undefined} />

      <Sheet open={deleting !== null} onOpenChange={(o) => !o && !del.isPending && setDeleting(null)} title="Hapus catatan?" description={deleting ? `${deleting.catatan?.trim() || deleting.categoryName} · ${formatRupiah(deleting.nominal)}` : undefined}>
        {deleteError ? (
          <p role="alert" className="mb-3 text-sm font-medium text-danger">
            {deleteError}
          </p>
        ) : null}
        <div className="flex gap-2">
          <Button variant="secondary" className="flex-1" onClick={() => setDeleting(null)} disabled={del.isPending}>
            Batal
          </Button>
          <Button variant="danger" className="flex-1" disabled={del.isPending} onClick={() => deleting && confirmDelete(deleting)}>
            {del.isPending ? "Menghapus…" : "Hapus"}
          </Button>
        </div>
      </Sheet>
    </>
  );
}
