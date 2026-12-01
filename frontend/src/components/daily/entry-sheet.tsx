"use client";

import * as Dialog from "@radix-ui/react-dialog";
import { X } from "lucide-react";
import { useMemo, useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DatePicker } from "@/components/ui/date-picker";
import { Input } from "@/components/ui/field";
import { SegmentedControl } from "@/components/ui/segmented-control";
import { Skeleton } from "@/components/ui/skeleton";
import { useCreateDailyEntry, useDailyCategories, useUpdateDailyEntry, type DailyEntry, type DailyKind } from "@/lib/api/daily";
import { ApiError, describeError } from "@/lib/api/errors";
import type { DateStr } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { todayJakarta } from "@/lib/month";
import { cn } from "@/lib/utils";
import { AmountKeypad, applyKey } from "./amount-keypad";
import { CategoryChips } from "./category-chips";

export type EntrySheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  entry?: DailyEntry;
  defaultKind?: DailyKind;
  defaultTanggal?: DateStr;
};

const KIND_OPTIONS = [
  { value: "expense" as const, label: "Pengeluaran" },
  { value: "income" as const, label: "Pemasukan" },
];

const DISMISS_DISTANCE = 120;
const DISMISS_VELOCITY = 0.5;

function lastCategoryKey(kind: DailyKind) {
  return `dp-daily-last-cat-${kind}`;
}

function readLastCategory(kind: DailyKind): string | null {
  try {
    return localStorage.getItem(lastCategoryKey(kind));
  } catch {
    return null;
  }
}

function errorText(e: unknown): string {
  if (e instanceof ApiError && e.errors) {
    const first = Object.values(e.errors).flat()[0];
    if (first) return first;
  }
  return describeError(e);
}

export function EntrySheet({ open, onOpenChange, ...rest }: EntrySheetProps) {
  const opener = useRef<HTMLElement | null>(null);
  const contentRef = useRef<HTMLDivElement>(null);
  return (
    <Dialog.Root open={open} onOpenChange={onOpenChange}>
      <Dialog.Portal>
        <Dialog.Overlay className="anim-overlay fixed inset-0 z-50 bg-(--overlay) backdrop-blur-sm" />
        <Dialog.Content
          ref={contentRef}
          aria-describedby={undefined}
          onOpenAutoFocus={() => {
            opener.current = document.activeElement instanceof HTMLElement ? document.activeElement : null;
          }}
          onCloseAutoFocus={(e) => {
            const el = opener.current;
            if (el?.isConnected) {
              e.preventDefault();
              el.focus();
            }
          }}
          className="anim-sheet fixed inset-x-0 bottom-0 z-50 flex max-h-[96dvh] flex-col rounded-t-3xl border border-border-strong bg-surface shadow-2xl sm:inset-x-auto sm:bottom-auto sm:left-1/2 sm:top-1/2 sm:w-full sm:max-w-md sm:-translate-x-1/2 sm:-translate-y-1/2 sm:rounded-3xl"
        >
          <Body contentRef={contentRef} onOpenChange={onOpenChange} {...rest} />
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}

function useDragToDismiss(contentRef: React.RefObject<HTMLDivElement | null>, dismiss: () => void) {
  const drag = useRef<{ startY: number; samples: { t: number; y: number }[] } | null>(null);

  function offset(dy: number) {
    // Upward pull meets resistance instead of lifting the sheet off the bottom edge.
    return dy < 0 ? dy / 6 : dy;
  }

  return {
    onPointerDown(e: React.PointerEvent<HTMLElement>) {
      const el = contentRef.current;
      if (!el) return;
      e.currentTarget.setPointerCapture(e.pointerId);
      el.style.transition = "none";
      drag.current = { startY: e.clientY, samples: [{ t: e.timeStamp, y: e.clientY }] };
    },
    onPointerMove(e: React.PointerEvent<HTMLElement>) {
      const d = drag.current;
      const el = contentRef.current;
      if (!d || !el) return;
      d.samples.push({ t: e.timeStamp, y: e.clientY });
      if (d.samples.length > 6) d.samples.shift();
      el.style.transform = `translateY(${offset(e.clientY - d.startY)}px)`;
    },
    onPointerUp(e: React.PointerEvent<HTMLElement>) {
      const d = drag.current;
      const el = contentRef.current;
      drag.current = null;
      if (!d || !el) return;
      const first = d.samples[0];
      const last = d.samples[d.samples.length - 1];
      const velocity = last.t > first.t ? (last.y - first.y) / (last.t - first.t) : 0;
      const dy = e.clientY - d.startY;
      if (dy > DISMISS_DISTANCE || velocity > DISMISS_VELOCITY) {
        el.style.transition = "transform 180ms ease-in";
        el.style.transform = "translateY(105%)";
        window.setTimeout(() => {
          el.style.animation = "none";
          dismiss();
        }, 180);
      } else {
        el.style.transition = "transform 320ms cubic-bezier(0.22, 1, 0.36, 1)";
        el.style.transform = "";
      }
    },
    onPointerCancel() {
      const el = contentRef.current;
      drag.current = null;
      if (!el) return;
      el.style.transition = "transform 320ms cubic-bezier(0.22, 1, 0.36, 1)";
      el.style.transform = "";
    },
  };
}

function Body({
  contentRef,
  onOpenChange,
  entry,
  defaultKind = "expense",
  defaultTanggal,
}: Omit<EntrySheetProps, "open"> & { contentRef: React.RefObject<HTMLDivElement | null> }) {
  const edit = Boolean(entry);
  const categories = useDailyCategories();
  const create = useCreateDailyEntry();
  const update = useUpdateDailyEntry();
  const pending = create.isPending || update.isPending;

  const [kind, setKind] = useState<DailyKind>(entry?.kind ?? defaultKind);
  const [digits, setDigits] = useState(entry ? String(entry.nominal) : "");
  const [picked, setPicked] = useState<string | null>(null);
  const [catatan, setCatatan] = useState(entry?.catatan ?? "");
  const [tanggal, setTanggal] = useState<DateStr>(entry?.tanggal ?? defaultTanggal ?? todayJakarta());
  const [error, setError] = useState<string | null>(null);

  const list = useMemo(() => (categories.data ?? []).filter((c) => c.kind === kind && !c.isArchived), [categories.data, kind]);
  const fallback = entry && entry.kind === kind ? entry.categoryId : readLastCategory(kind);
  const categoryId = [picked, fallback].find((id) => id && list.some((c) => c.id === id)) ?? null;
  const staleCategory = Boolean(entry && entry.kind === kind && categories.data && !list.some((c) => c.id === entry.categoryId));

  const nominal = digits === "" ? 0 : Number(digits);
  const canSave = nominal > 0 && categoryId !== null && !pending;
  const dismiss = useDragToDismiss(contentRef, () => onOpenChange(false));

  function save(e: React.FormEvent) {
    e.preventDefault();
    if (!canSave || !categoryId) return;
    setError(null);
    const body = { tanggal, nominal, categoryId, catatan: catatan.trim() || null };
    const done = () => {
      try {
        localStorage.setItem(lastCategoryKey(kind), categoryId);
      } catch {
        // Remembering the last category is a convenience only.
      }
      toast.success(edit ? "Catatan diperbarui" : `${formatRupiah(nominal)} tercatat`);
      onOpenChange(false);
    };
    const opts = { onSuccess: done, onError: (err: unknown) => setError(errorText(err)) };
    if (entry) update.mutate({ id: entry.id, ...body }, opts);
    else create.mutate(body, opts);
  }

  function onKeyDown(e: React.KeyboardEvent) {
    // React bubbles events from portals (the date picker popover) through the form too.
    if (!e.currentTarget.contains(e.target as Node)) return;
    const t = e.target as HTMLElement;
    if (t.tagName === "INPUT" || t.tagName === "TEXTAREA" || e.ctrlKey || e.metaKey || e.altKey) return;
    if (/^\d$/.test(e.key)) setDigits((d) => applyKey(d, e.key));
    else if (e.key === "Backspace") setDigits((d) => applyKey(d, "back"));
  }

  const title = edit ? "Ubah catatan" : kind === "expense" ? "Catat pengeluaran" : "Catat pemasukan";

  return (
    <form onSubmit={save} onKeyDown={onKeyDown} className="flex min-h-0 flex-1 flex-col">
      <div className="relative shrink-0 px-5 pt-2">
        <div {...dismiss} className="touch-none select-none sm:cursor-default">
          <div aria-hidden className="mx-auto mb-2 h-1.5 w-10 rounded-full bg-border-strong sm:hidden" />
          <Dialog.Title className="pr-12 text-lg font-semibold tracking-tight sm:pt-3">{title}</Dialog.Title>
        </div>
        <Dialog.Close
          aria-label="Tutup"
          className="absolute right-2 top-3 inline-flex size-11 items-center justify-center rounded-full text-muted transition-colors hover:bg-surface-2 hover:text-text sm:top-5"
        >
          <X className="size-5" aria-hidden />
        </Dialog.Close>
        <SegmentedControl
          label="Jenis catatan"
          options={KIND_OPTIONS}
          value={kind}
          onChange={(v) => {
            setKind(v);
            setPicked(null);
          }}
          className="mt-3 w-full [&>button]:flex-1"
        />
        <div role="status" className="py-4 text-center tabular-nums">
          <span className="sr-only">Nominal </span>
          <span className={cn("align-[0.55em] text-lg font-medium", digits ? "text-muted" : "text-muted/60")}>Rp</span>
          <span className={cn("ml-1 text-[2.5rem] font-semibold leading-none tracking-tight", digits ? "text-text" : "text-muted/60")}>
            {digits ? formatRupiah(nominal).slice(2) : "0"}
          </span>
        </div>
      </div>

      <div className="min-h-0 flex-1 space-y-3 overflow-y-auto px-5 pb-3">
        {categories.isPending ? (
          <div className="flex flex-wrap gap-2" aria-busy>
            {[0, 1, 2, 3, 4].map((i) => (
              <Skeleton key={i} className="h-11 w-28 rounded-full" />
            ))}
          </div>
        ) : categories.isError ? (
          <div role="alert" className="flex items-center justify-between gap-3 rounded-2xl bg-danger-soft px-4 py-3 text-sm text-danger">
            <span>Kategori tidak dapat dimuat.</span>
            <Button variant="secondary" className="min-h-9 px-3" onClick={() => categories.refetch()}>
              Coba lagi
            </Button>
          </div>
        ) : (
          <>
            <CategoryChips categories={list} value={categoryId} onChange={setPicked} label="Kategori" />
            {staleCategory ? <p className="text-xs text-muted">Kategori lama sudah diarsipkan. Pilih kategori baru.</p> : null}
          </>
        )}
        <div className="flex gap-2">
          <DatePicker value={tanggal} onValueChange={setTanggal} aria-label="Tanggal" className="w-40 shrink-0" />
          <Input
            aria-label="Catatan"
            placeholder="Catatan (opsional)"
            maxLength={200}
            autoComplete="off"
            enterKeyHint="done"
            value={catatan}
            onChange={(e) => setCatatan(e.target.value)}
          />
        </div>
      </div>

      <div className="shrink-0 space-y-2 border-t border-border px-5 pb-[max(1rem,env(safe-area-inset-bottom))] pt-3">
        {error ? (
          <p role="alert" className="text-sm font-medium text-danger">
            {error}
          </p>
        ) : null}
        <AmountKeypad digits={digits} onChange={setDigits} />
        <Button type="submit" disabled={!canSave} className="h-12 w-full text-base">
          {pending ? "Menyimpan…" : "Simpan"}
        </Button>
      </div>
    </form>
  );
}
