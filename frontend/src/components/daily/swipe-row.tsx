"use client";

import { Ellipsis, Pencil, Trash2 } from "lucide-react";
import { useLayoutEffect, useRef } from "react";
import type { DailyEntry } from "@/lib/api/daily";
import { formatRupiah } from "@/lib/format";
import { cn } from "@/lib/utils";
import { CategoryIcon } from "./category-icon";

const ACTIONS_WIDTH = 144;
const LOCK_DISTANCE = 10;
const PROJECTION_MS = 180;
const SETTLE = "transform 320ms cubic-bezier(0.22, 1, 0.36, 1)";

function renderedX(el: HTMLElement, fallback: number): number {
  if (typeof DOMMatrix === "undefined") return fallback;
  const t = getComputedStyle(el).transform;
  return !t || t === "none" ? 0 : new DOMMatrix(t).m41;
}

// Pulling past either end resists, so the row never detaches from the actions it reveals.
function resist(x: number): number {
  if (x > 0) return x / 4;
  if (x < -ACTIONS_WIDTH) return -ACTIONS_WIDTH + (x + ACTIONS_WIDTH) / 4;
  return x;
}

export function SwipeRow({
  entry,
  open,
  onOpenChange,
  onEdit,
  onDelete,
}: {
  entry: DailyEntry;
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onEdit: () => void;
  onDelete: () => void;
}) {
  const surface = useRef<HTMLDivElement>(null);
  const aksi = useRef<HTMLButtonElement>(null);
  const editBtn = useRef<HTMLButtonElement>(null);
  const x = useRef(0);
  const gesture = useRef<{ id: number; sx: number; sy: number; base: number; axis: "x" | "y" | null; samples: { t: number; x: number }[] } | null>(null);
  const justDragged = useRef(false);

  useLayoutEffect(() => {
    const el = surface.current;
    if (!el || gesture.current?.axis === "x") return;
    x.current = open ? -ACTIONS_WIDTH : 0;
    el.style.transition = SETTLE;
    el.style.transform = `translateX(${x.current}px)`;
  }, [open]);

  function onPointerDown(e: React.PointerEvent<HTMLDivElement>) {
    const el = surface.current;
    if (!el || (e.pointerType === "mouse" && e.button !== 0)) return;
    // Grab from where the row visually is, so a swipe that interrupts the settle animation does not jump.
    const base = renderedX(el, x.current);
    el.style.transition = "none";
    el.style.transform = `translateX(${base}px)`;
    gesture.current = { id: e.pointerId, sx: e.clientX, sy: e.clientY, base, axis: null, samples: [{ t: e.timeStamp, x: e.clientX }] };
  }

  function onPointerMove(e: React.PointerEvent<HTMLDivElement>) {
    const g = gesture.current;
    const el = surface.current;
    if (!g || !el || g.id !== e.pointerId) return;
    const dx = e.clientX - g.sx;
    const dy = e.clientY - g.sy;
    if (g.axis === null) {
      if (Math.abs(dx) < LOCK_DISTANCE && Math.abs(dy) < LOCK_DISTANCE) return;
      g.axis = Math.abs(dx) > Math.abs(dy) ? "x" : "y";
      if (g.axis === "x") e.currentTarget.setPointerCapture(e.pointerId);
    }
    if (g.axis !== "x") return;
    g.samples.push({ t: e.timeStamp, x: e.clientX });
    if (g.samples.length > 6) g.samples.shift();
    x.current = resist(g.base + dx);
    el.style.transform = `translateX(${x.current}px)`;
  }

  function finish(cancelled: boolean) {
    const g = gesture.current;
    const el = surface.current;
    gesture.current = null;
    if (!g || !el) return;
    if (g.axis !== "x") {
      // A tap or vertical scroll never moved the row, but pointer-down froze it mid-settle: put the transition back.
      el.style.transition = SETTLE;
      el.style.transform = `translateX(${x.current}px)`;
      return;
    }
    justDragged.current = true;
    window.setTimeout(() => (justDragged.current = false), 60);
    const first = g.samples[0];
    const last = g.samples[g.samples.length - 1];
    const v = !cancelled && last.t > first.t ? (last.x - first.x) / (last.t - first.t) : 0;
    const projected = x.current + v * PROJECTION_MS;
    const next = projected < -ACTIONS_WIDTH / 2;
    x.current = next ? -ACTIONS_WIDTH : 0;
    el.style.transition = SETTLE;
    el.style.transform = `translateX(${x.current}px)`;
    if (next !== open) onOpenChange(next);
  }

  function toggleFromButton() {
    onOpenChange(!open);
    if (!open) requestAnimationFrame(() => editBtn.current?.focus());
  }

  const isIncome = entry.kind === "income";
  const title = entry.catatan?.trim() || entry.categoryName;

  return (
    <div
      className="relative overflow-hidden"
      onKeyDown={(e) => {
        if (e.key === "Escape" && open) {
          e.stopPropagation();
          onOpenChange(false);
          aksi.current?.focus();
        }
      }}
    >
      <div aria-hidden={!open} inert={!open} className="absolute inset-y-0 right-0 flex" style={{ width: ACTIONS_WIDTH }}>
        <button
          ref={editBtn}
          type="button"
          onClick={() => {
            aksi.current?.focus();
            onOpenChange(false);
            onEdit();
          }}
          className="flex flex-1 flex-col items-center justify-center gap-1 bg-accent text-xs font-semibold text-accent-fg active:brightness-90"
        >
          <Pencil className="size-5" aria-hidden />
          Edit
        </button>
        <button
          type="button"
          onClick={() => {
            aksi.current?.focus();
            onOpenChange(false);
            onDelete();
          }}
          className="flex flex-1 flex-col items-center justify-center gap-1 bg-danger text-xs font-semibold text-background active:brightness-90"
        >
          <Trash2 className="size-5" aria-hidden />
          Hapus
        </button>
      </div>

      <div
        ref={surface}
        onPointerDown={onPointerDown}
        onPointerMove={onPointerMove}
        onPointerUp={() => finish(false)}
        onPointerCancel={() => finish(true)}
        className="relative flex touch-pan-y items-center bg-surface"
      >
        <button
          type="button"
          aria-haspopup="dialog"
          onClick={() => {
            if (justDragged.current) return;
            if (open) onOpenChange(false);
            else onEdit();
          }}
          className="flex min-h-16 min-w-0 flex-1 items-center gap-3 px-4 py-2.5 text-left transition-colors active:bg-surface-2"
        >
          <CategoryIcon icon={entry.categoryIcon} warna={entry.categoryWarna} />
          <span className="min-w-0 flex-1">
            <span className="block truncate text-[0.9375rem] font-medium">{title}</span>
            {entry.catatan?.trim() ? <span className="block truncate text-xs text-muted">{entry.categoryName}</span> : null}
          </span>
          <span className={cn("shrink-0 text-[0.9375rem] font-semibold tabular-nums", isIncome && "text-success")}>
            {isIncome ? "+" : "-"}
            {formatRupiah(entry.nominal)}
          </span>
        </button>
        <button
          ref={aksi}
          type="button"
          aria-label={`Aksi ${title}`}
          aria-expanded={open}
          onClick={toggleFromButton}
          className="mr-1 inline-flex size-11 shrink-0 items-center justify-center rounded-full text-muted transition-colors hover:bg-surface-2 hover:text-text active:scale-90"
        >
          <Ellipsis className="size-5" aria-hidden />
        </button>
      </div>
    </div>
  );
}
