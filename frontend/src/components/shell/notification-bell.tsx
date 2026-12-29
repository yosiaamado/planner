"use client";

import * as Popover from "@radix-ui/react-popover";
import { Bell } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { TransactionFormSheet } from "@/components/transactions/transaction-form-sheet";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { type NotificationItem, type OverdueBill, useMarkAllNotificationsRead, useMarkNotificationRead, useNotifications, useUnreadCount } from "@/lib/api/notifications";
import { formatRupiah } from "@/lib/format";
import { formatDateShort, todayJakarta } from "@/lib/month";
import { cn } from "@/lib/utils";

// Invitations never carry the code (an unverified email must not be enough to join).
const NO_LINK_HINT = "Minta kode undangan ke pemilik.";

// Only in-app paths; anything else is treated like a notification without a link.
const isAppPath = (link: string | null): link is string => !!link && link.startsWith("/") && !link.startsWith("//") && !link.startsWith("/\\");

function when(iso: string): string {
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? "" : formatDateShort(todayJakarta(d));
}

export function NotificationBell() {
  const router = useRouter();
  const [open, setOpen] = useState(false);
  const count = useUnreadCount();
  const list = useNotifications(open);
  const markRead = useMarkNotificationRead();
  const markAll = useMarkAllNotificationsRead();
  const unread = count.data?.belumDibaca ?? 0;
  const lateCount = count.data?.terlambat ?? 0;
  const total = unread + lateCount;
  const badge = total > 9 ? "9+" : String(total);
  const label = ["Notifikasi", unread > 0 ? `${unread} belum dibaca` : null, lateCount > 0 ? `${lateCount} tagihan lewat jatuh tempo` : null].filter(Boolean).join(", ");
  const items = list.data?.items ?? [];
  const late = list.data?.terlambat ?? [];
  const [paying, setPaying] = useState<OverdueBill | null>(null);

  function onItem(n: NotificationItem) {
    if (!n.dibaca) markRead.mutate(n.id);
    if (isAppPath(n.link)) {
      setOpen(false);
      router.push(n.link);
    }
  }

  return (
    <>
    <Popover.Root open={open} onOpenChange={setOpen}>
      <Popover.Trigger asChild>
        <button
          type="button"
          aria-label={label}
          className="relative inline-flex size-11 shrink-0 items-center justify-center rounded-full border border-border-strong text-muted transition-colors hover:bg-surface-2 hover:text-text"
        >
          <Bell className="size-5" aria-hidden />
          {total > 0 ? (
            <span
              data-testid="notif-badge"
              aria-hidden
              className="absolute -right-0.5 -top-0.5 flex min-w-5 items-center justify-center rounded-full bg-danger px-1 text-[11px] font-semibold leading-5 tabular-nums text-white"
            >
              {badge}
            </span>
          ) : null}
        </button>
      </Popover.Trigger>
      <Popover.Portal>
        <Popover.Content
          aria-label="Notifikasi"
          align="end"
          sideOffset={8}
          collisionPadding={8}
          className="anim-overlay z-50 flex max-h-[min(32rem,80dvh)] w-[min(24rem,calc(100vw-1rem))] flex-col rounded-2xl border border-border-strong bg-surface text-text shadow-xl"
        >
          <div className="flex items-center justify-between gap-2 border-b border-border px-4 py-2">
            <h2 className="text-sm font-semibold">Notifikasi</h2>
            <Button variant="ghost" className="min-h-11 px-2 text-xs" disabled={unread === 0 || markAll.isPending} onClick={() => markAll.mutate()}>
              Tandai semua dibaca
            </Button>
          </div>
          <div className="min-h-0 flex-1 overflow-y-auto">
            {list.isPending ? (
              <div aria-busy="true" aria-label="Memuat notifikasi" className="space-y-2 p-4">
                <Skeleton className="h-12 rounded-xl" />
                <Skeleton className="h-12 rounded-xl" />
              </div>
            ) : list.isError ? (
              <div className="space-y-2 p-4">
                <p role="alert" className="text-sm font-medium text-danger">
                  {describeError(list.error)}
                </p>
                <Button variant="secondary" onClick={() => void list.refetch()}>
                  Coba lagi
                </Button>
              </div>
            ) : items.length + late.length === 0 ? (
              <p className="p-6 text-center text-sm text-muted">Belum ada notifikasi</p>
            ) : (
              <>
              {late.length > 0 ? (
                <section aria-labelledby="terlambat-title" className="border-b border-border py-2">
                  <h3 id="terlambat-title" className="px-4 pb-1 pt-1 text-xs font-semibold text-danger">
                    Lewat jatuh tempo
                  </h3>
                  <ul>
                    {late.map((b) => (
                      <li key={b.platformId + b.bulan}>
                        <button
                          type="button"
                          onClick={() => {
                            setOpen(false);
                            setPaying(b);
                          }}
                          className="flex min-h-11 w-full items-start justify-between gap-3 px-4 py-2 text-left transition-colors hover:bg-surface-2"
                        >
                          <span className="min-w-0">
                            <span className="block text-sm font-semibold">{b.platformName}</span>
                            <span className="block text-sm text-muted">
                              Jatuh tempo {formatDateShort(b.jatuhTempo)}. Ketuk untuk catat bayar.
                            </span>
                          </span>
                          <span className="shrink-0 text-sm font-semibold tabular-nums">{formatRupiah(b.sisa)}</span>
                        </button>
                      </li>
                    ))}
                  </ul>
                </section>
              ) : null}
              <ul className="divide-y divide-border">
                {items.map((n) => (
                  <li key={n.id}>
                    <button
                      type="button"
                      onClick={() => onItem(n)}
                      className={cn("flex min-h-11 w-full items-start gap-3 px-4 py-3 text-left transition-colors hover:bg-surface-2", !n.dibaca && "bg-accent-soft/40")}
                    >
                      <span aria-hidden className={cn("mt-1.5 size-2 shrink-0 rounded-full", n.dibaca ? "bg-transparent" : "bg-accent")} />
                      <span className="min-w-0 flex-1">
                        <span className="flex items-baseline justify-between gap-2">
                          <span className={cn("text-sm", n.dibaca ? "font-medium" : "font-semibold")}>{n.judul}</span>
                          <span className="shrink-0 text-xs tabular-nums text-muted">{when(n.dibuat)}</span>
                        </span>
                        <span className="mt-0.5 block break-words text-sm text-muted">{n.pesan}</span>
                        {n.link === null && n.tipe === "jp_undangan" ? <span className="mt-1 block text-xs font-medium text-warning">{NO_LINK_HINT}</span> : null}
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
              </>
            )}
          </div>
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
    <TransactionFormSheet
      key={paying ? paying.platformId + paying.bulan : "none"}
      open={paying !== null}
      onOpenChange={(o) => !o && setPaying(null)}
      initial={paying ? { platformId: paying.platformId, nominal: paying.sisa, bulanAnggaran: paying.bulan } : undefined}
    />
    </>
  );
}
