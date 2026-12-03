"use client";

import { ChevronLeft, ChevronRight } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import type { DateStr } from "@/lib/api/types";
import {
  MONTH_NAMES_ID,
  WEEKDAYS_ID,
  addDays,
  addMonths,
  daysInMonth,
  formatDateShort,
  monthOf,
  todayJakarta,
  weekdayMondayFirst,
} from "@/lib/month";
import { cn } from "@/lib/utils";
import { PickerSurface, type PickerFieldProps } from "./picker-surface";

type View = "day" | "year" | "month";

export type DatePickerProps = PickerFieldProps & {
  value: DateStr | null;
  onValueChange: (d: DateStr) => void;
  min?: DateStr;
  max?: DateStr;
  title?: string;
};

const stepBtn =
  "inline-flex size-11 items-center justify-center rounded-full text-muted transition-colors hover:bg-surface-2 hover:text-text disabled:pointer-events-none disabled:opacity-40";

function pickBtn(current: boolean, today: boolean) {
  return cn(
    "flex min-h-11 items-center justify-center rounded-xl text-sm tabular-nums transition-colors hover:bg-surface-2 disabled:pointer-events-none disabled:opacity-40",
    today && !current && "font-semibold text-accent-text",
    current && "bg-accent font-semibold text-accent-fg hover:bg-accent",
  );
}

function clampDate(d: DateStr, min?: DateStr, max?: DateStr): DateStr {
  if (min && d < min) return min;
  if (max && d > max) return max;
  return d;
}

function shiftMonth(d: DateStr, n: number): DateStr {
  const m = addMonths(monthOf(d), n);
  return `${m}-${String(Math.min(Number(d.slice(8, 10)), daysInMonth(m))).padStart(2, "0")}`;
}

const pad2 = (n: number) => String(n).padStart(2, "0");

export function DatePicker({
  value,
  onValueChange,
  min,
  max,
  title = "Pilih tanggal",
  ...fieldProps
}: DatePickerProps) {
  const escapeGuardRef = useRef<(() => boolean) | null>(null);
  return (
    <PickerSurface
      title={title}
      display={value ? formatDateShort(value) : null}
      fieldProps={fieldProps}
      escapeGuard={escapeGuardRef}
    >
      {({ close }) => (
        <Panel
          escapeGuardRef={escapeGuardRef}
          value={value}
          min={min}
          max={max}
          onPick={(d) => {
            onValueChange(d);
            close();
          }}
        />
      )}
    </PickerSurface>
  );
}

function Panel({
  value,
  min,
  max,
  onPick,
  escapeGuardRef,
}: {
  value: DateStr | null;
  min?: DateStr;
  max?: DateStr;
  onPick: (d: DateStr) => void;
  escapeGuardRef: React.RefObject<(() => boolean) | null>;
}) {
  const today = todayJakarta();
  const [view, setView] = useState<View>("day");
  const [yearStart, setYearStart] = useState(0);
  const prevView = useRef<View>("day");
  const [cursor, setCursor] = useState<DateStr>(() =>
    clampDate(value ?? today, min, max),
  );
  const root = useRef<HTMLDivElement>(null);
  const moved = useRef(false);
  const month = monthOf(cursor);
  const [y, mo] = month.split("-").map(Number);
  const lead = weekdayMondayFirst(`${month}-01`);
  const total = daysInMonth(month);
  const cells: (number | null)[] = [
    ...Array<null>(lead).fill(null),
    ...Array.from({ length: total }, (_, i) => i + 1),
  ];
  while (cells.length % 7) cells.push(null);
  const rows = Array.from({ length: cells.length / 7 }, (_, r) =>
    cells.slice(r * 7, r * 7 + 7),
  );
  const outside = (d: DateStr) =>
    (min !== undefined && d < min) || (max !== undefined && d > max);

  useEffect(() => {
    if (!moved.current) return;
    moved.current = false;
    root.current
      ?.querySelector<HTMLElement>(`[data-date="${cursor}"]`)
      ?.focus();
  }, [cursor]);

  useEffect(() => {
    escapeGuardRef.current = () => {
      if (view === "day") return false;
      setView("day");
      return true;
    };
    return () => {
      escapeGuardRef.current = null;
    };
  }, [view, escapeGuardRef]);

  useEffect(() => {
    if (prevView.current === view) return;
    prevView.current = view;
    const sel =
      view === "day"
        ? `[data-date="${cursor}"]`
        : "[data-current], [data-pick]:not(:disabled)";
    root.current?.querySelector<HTMLElement>(sel)?.focus();
  }, [view, cursor]);

  const yearOutside = (yr: number) =>
    (min !== undefined && `${yr}-12-31` < min) ||
    (max !== undefined && `${yr}-01-01` > max);
  const monthOutside = (yr: number, m: number) => {
    const key = `${yr}-${pad2(m)}`;
    return (
      (min !== undefined && `${key}-${pad2(daysInMonth(key))}` < min) ||
      (max !== undefined && `${key}-01` > max)
    );
  };

  function pickMonth(yr: number, m: number) {
    const key = `${yr}-${pad2(m)}`;
    go(
      `${key}-${pad2(Math.min(Number(cursor.slice(8, 10)), daysInMonth(key)))}`,
    );
    setView("day");
  }

  function go(d: DateStr) {
    moved.current = true;
    setCursor(clampDate(d, min, max));
  }

  function onKeyDown(e: React.KeyboardEvent) {
    const dow = weekdayMondayFirst(cursor);
    const next: Record<string, DateStr> = {
      ArrowLeft: addDays(cursor, -1),
      ArrowRight: addDays(cursor, 1),
      ArrowUp: addDays(cursor, -7),
      ArrowDown: addDays(cursor, 7),
      Home: addDays(cursor, -dow),
      End: addDays(cursor, 6 - dow),
      PageUp: shiftMonth(cursor, e.shiftKey ? -12 : -1),
      PageDown: shiftMonth(cursor, e.shiftKey ? 12 : 1),
    };
    if (!(e.key in next)) return;
    e.preventDefault();
    go(next[e.key]);
  }

  const prev = clampDate(shiftMonth(cursor, -1), min, max);
  const nextM = clampDate(shiftMonth(cursor, 1), min, max);

  return (
    <div ref={root}>
      <div className="mb-2 flex items-center justify-between">
        {view === "day" ? (
          <button
            type="button"
            aria-label="Bulan sebelumnya"
            disabled={monthOf(prev) === month}
            onClick={() => setCursor(prev)}
            className={stepBtn}
          >
            <ChevronLeft className="size-5" aria-hidden />
          </button>
        ) : (
          <button
            type="button"
            aria-label="Tahun sebelumnya"
            disabled={
              view === "year" ? yearOutside(yearStart - 1) : yearOutside(y - 1)
            }
            onClick={() =>
              view === "year"
                ? setYearStart(yearStart - 12)
                : setCursor(clampDate(shiftMonth(cursor, -12), min, max))
            }
            className={stepBtn}
          >
            <ChevronLeft className="size-5" aria-hidden />
          </button>
        )}
        <div aria-live="polite" className="text-base font-semibold">
          {view === "year" ? (
            <span className="tabular-nums">
              {yearStart} – {yearStart + 11}
            </span>
          ) : (
            <button
              type="button"
              onClick={() => {
                setYearStart(y - 5);
                setView("year");
              }}
              className="inline-flex min-h-11 items-center gap-1 rounded-xl px-3 transition-colors hover:bg-surface-2"
            >
              {view === "day" ? `${MONTH_NAMES_ID[mo - 1]} ` : ""}
              <span className="tabular-nums">{y}</span>
            </button>
          )}
        </div>
        {view === "day" ? (
          <button
            type="button"
            aria-label="Bulan berikutnya"
            disabled={monthOf(nextM) === month}
            onClick={() => setCursor(nextM)}
            className={stepBtn}
          >
            <ChevronRight className="size-5" aria-hidden />
          </button>
        ) : (
          <button
            type="button"
            aria-label="Tahun berikutnya"
            disabled={
              view === "year" ? yearOutside(yearStart + 12) : yearOutside(y + 1)
            }
            onClick={() =>
              view === "year"
                ? setYearStart(yearStart + 12)
                : setCursor(clampDate(shiftMonth(cursor, 12), min, max))
            }
            className={stepBtn}
          >
            <ChevronRight className="size-5" aria-hidden />
          </button>
        )}
      </div>
      {view === "year" ? (
        <div
          role="group"
          aria-label="Pilih tahun"
          className="grid grid-cols-3 gap-1"
        >
          {Array.from({ length: 12 }, (_, i) => yearStart + i).map((yr) => {
            const off = yearOutside(yr);
            const current = yr === y;
            return (
              <button
                key={yr}
                type="button"
                disabled={off}
                data-pick=""
                data-current={current ? "" : undefined}
                aria-pressed={current}
                onClick={() => {
                  setCursor(
                    clampDate(
                      `${yr}-${pad2(mo)}-${pad2(Math.min(Number(cursor.slice(8, 10)), daysInMonth(`${yr}-${pad2(mo)}`)))}`,
                      min,
                      max,
                    ),
                  );
                  setView("month");
                }}
                className={pickBtn(current, yr === Number(today.slice(0, 4)))}
              >
                {yr}
              </button>
            );
          })}
        </div>
      ) : null}
      {view === "month" ? (
        <div
          role="group"
          aria-label="Pilih bulan"
          className="grid grid-cols-3 gap-1"
        >
          {MONTH_NAMES_ID.map((name, i) => {
            const current = i + 1 === mo;
            return (
              <button
                key={name}
                type="button"
                disabled={monthOutside(y, i + 1)}
                data-pick=""
                data-current={current ? "" : undefined}
                aria-pressed={current}
                onClick={() => pickMonth(y, i + 1)}
                className={pickBtn(
                  current,
                  today.slice(0, 7) === `${y}-${pad2(i + 1)}`,
                )}
              >
                {name}
              </button>
            );
          })}
        </div>
      ) : null}
      {view === "day" ? (
        <div
          role="grid"
          aria-label={`${MONTH_NAMES_ID[mo - 1]} ${y}`}
          onKeyDown={onKeyDown}
        >
          <div role="row" className="grid grid-cols-7">
            {WEEKDAYS_ID.map((w) => (
              <div
                key={w}
                role="columnheader"
                className="py-1 text-center text-xs font-medium text-muted"
              >
                {w}
              </div>
            ))}
          </div>
          {rows.map((row, r) => (
            <div key={r} role="row" className="grid grid-cols-7">
              {row.map((day, c) => {
                if (day === null)
                  return <div key={c} role="gridcell" aria-hidden />;
                const d = `${month}-${String(day).padStart(2, "0")}`;
                const disabled = outside(d);
                const selected = d === value;
                const focused = d === cursor;
                return (
                  <div key={c} role="gridcell" aria-selected={selected}>
                    <button
                      type="button"
                      data-date={d}
                      data-autofocus={focused ? "" : undefined}
                      tabIndex={focused ? 0 : -1}
                      aria-label={`${day} ${MONTH_NAMES_ID[mo - 1]} ${y}`}
                      aria-current={d === today ? "date" : undefined}
                      aria-disabled={disabled || undefined}
                      onClick={() => {
                        if (!disabled) onPick(d);
                      }}
                      className={cn(
                        "mx-auto flex size-11 items-center justify-center rounded-full text-sm tabular-nums transition-colors",
                        disabled
                          ? "cursor-not-allowed text-muted opacity-50"
                          : "hover:bg-surface-2",
                        d === today &&
                          !selected &&
                          "font-semibold text-accent-text",
                        selected &&
                          "bg-accent font-semibold text-accent-fg hover:bg-accent",
                      )}
                    >
                      {day}
                    </button>
                  </div>
                );
              })}
            </div>
          ))}
        </div>
      ) : null}
      {view === "day" ? (
        <button
          type="button"
          disabled={outside(today)}
          onClick={() => onPick(today)}
          className="mt-2 inline-flex min-h-11 w-full items-center justify-center rounded-xl text-sm font-medium text-accent-text transition-colors hover:bg-surface-2 disabled:pointer-events-none disabled:opacity-40"
        >
          Hari ini
        </button>
      ) : null}
    </div>
  );
}
