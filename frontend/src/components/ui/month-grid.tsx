"use client";

import { ChevronLeft, ChevronRight } from "lucide-react";
import { useEffect, useRef } from "react";
import type { Month } from "@/lib/api/types";
import { MONTH_NAMES_ID, addMonths, clampMonth, monthLabelShort } from "@/lib/month";
import { cn } from "@/lib/utils";

const stepBtn = "inline-flex size-11 items-center justify-center rounded-full text-muted transition-colors hover:bg-surface-2 hover:text-text disabled:pointer-events-none disabled:opacity-40";

export function MonthGrid({
  cursor,
  onCursorChange,
  onSelect,
  min,
  max,
  isSelected,
  isInRange,
  label,
}: {
  cursor: Month;
  onCursorChange: (m: Month) => void;
  onSelect: (m: Month) => void;
  min?: Month;
  max?: Month;
  isSelected: (m: Month) => boolean;
  isInRange?: (m: Month) => boolean;
  label: string;
}) {
  const root = useRef<HTMLDivElement>(null);
  const moved = useRef(false);
  const year = Number(cursor.slice(0, 4));
  const prev = clampMonth(addMonths(cursor, -12), min, max);
  const next = clampMonth(addMonths(cursor, 12), min, max);

  useEffect(() => {
    if (!moved.current) return;
    moved.current = false;
    root.current?.querySelector<HTMLElement>(`[data-month="${cursor}"]`)?.focus();
  }, [cursor]);

  function go(m: Month) {
    moved.current = true;
    onCursorChange(clampMonth(m, min, max));
  }

  function onKeyDown(e: React.KeyboardEvent) {
    const mo = Number(cursor.slice(5, 7));
    const delta: Record<string, number> = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -3, ArrowDown: 3, PageUp: -12, PageDown: 12, Home: -(mo - 1), End: 12 - mo };
    const d = delta[e.key];
    if (d === undefined) return;
    e.preventDefault();
    go(addMonths(cursor, d));
  }

  return (
    <div ref={root}>
      <div className="mb-2 flex items-center justify-between">
        <button type="button" aria-label="Tahun sebelumnya" disabled={prev.slice(0, 4) === cursor.slice(0, 4)} onClick={() => onCursorChange(prev)} className={stepBtn}>
          <ChevronLeft className="size-5" aria-hidden />
        </button>
        <div aria-live="polite" className="text-base font-semibold tabular-nums">
          {year}
        </div>
        <button type="button" aria-label="Tahun berikutnya" disabled={next.slice(0, 4) === cursor.slice(0, 4)} onClick={() => onCursorChange(next)} className={stepBtn}>
          <ChevronRight className="size-5" aria-hidden />
        </button>
      </div>
      <div role="group" aria-label={label} onKeyDown={onKeyDown} className="grid grid-cols-3 gap-1">
        {MONTH_NAMES_ID.map((name, i) => {
          const m = `${year}-${String(i + 1).padStart(2, "0")}`;
          const disabled = (min !== undefined && m < min) || (max !== undefined && m > max);
          const selected = isSelected(m);
          const inRange = !selected && (isInRange?.(m) ?? false);
          const focused = m === cursor;
          return (
            <button
              key={m}
              type="button"
              data-month={m}
              data-autofocus={focused ? "" : undefined}
              tabIndex={focused ? 0 : -1}
              aria-label={`${name} ${year}`}
              aria-pressed={selected}
              aria-disabled={disabled || undefined}
              onClick={() => {
                if (disabled) return;
                onCursorChange(m);
                onSelect(m);
              }}
              className={cn(
                "inline-flex min-h-11 items-center justify-center rounded-xl text-sm font-medium transition-colors",
                disabled ? "cursor-not-allowed text-muted opacity-50" : "hover:bg-surface-2",
                inRange && "bg-accent-soft text-accent-text hover:bg-accent-soft",
                selected && "bg-accent text-accent-fg hover:bg-accent",
              )}
            >
              {monthLabelShort(m)}
            </button>
          );
        })}
      </div>
    </div>
  );
}
