"use client";

import { useState } from "react";
import type { Month } from "@/lib/api/types";
import { addMonths, clampMonth, formatMonthShort, monthOf, monthsBetween, todayJakarta } from "@/lib/month";
import { MonthGrid } from "./month-grid";
import { PickerSurface, type PickerFieldProps } from "./picker-surface";

export type MonthRange = { from: Month; to: Month };
export type MonthRangePreset = { label: string; months: number };

export type MonthRangePickerProps = Omit<PickerFieldProps, "placeholder"> & {
  value: MonthRange;
  onValueChange: (v: MonthRange) => void;
  min?: Month;
  max?: Month;
  maxSpan?: number;
  presets?: MonthRangePreset[];
  /** Where presets start; defaults to the calendar month. */
  current?: Month;
  title?: string;
};

export function MonthRangePicker({ value, onValueChange, min, max, maxSpan = 36, presets, current, title = "Pilih rentang bulan", ...fieldProps }: MonthRangePickerProps) {
  const span = monthsBetween(value.from, value.to);
  return (
    <PickerSurface title={title} display={`${formatMonthShort(value.from)} – ${formatMonthShort(value.to)} (${span} bulan)`} fieldProps={fieldProps}>
      {({ close }) => (
        <Panel
          value={value}
          min={min}
          max={max}
          maxSpan={maxSpan}
          presets={presets}
          current={current ?? monthOf(todayJakarta())}
          onCommit={(v) => {
            onValueChange(v);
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
  maxSpan,
  presets,
  current,
  onCommit,
}: {
  value: MonthRange;
  min?: Month;
  max?: Month;
  maxSpan: number;
  presets?: MonthRangePreset[];
  current: Month;
  onCommit: (v: MonthRange) => void;
}) {
  const [cursor, setCursor] = useState<Month>(() => clampMonth(value.from, min, max));
  const [anchor, setAnchor] = useState<Month | null>(null);
  const [error, setError] = useState<string | null>(null);

  function pick(m: Month) {
    if (!anchor) {
      setAnchor(m);
      setError(null);
      return;
    }
    const [from, to] = anchor <= m ? [anchor, m] : [m, anchor];
    if (monthsBetween(from, to) > maxSpan) {
      setError(`Maksimal ${maxSpan} bulan.`);
      return;
    }
    onCommit({ from, to });
  }

  const shown = anchor ? { from: anchor, to: anchor } : value;
  return (
    <div>
      {presets?.length ? (
        <div className="mb-3 flex flex-wrap gap-2">
          {presets.map((p) => {
            const to = addMonths(current, p.months - 1);
            const off = p.months > maxSpan || (min !== undefined && current < min) || (max !== undefined && to > max);
            return (
              <button
                key={p.label}
                type="button"
                disabled={off}
                onClick={() => onCommit({ from: current, to })}
                className="inline-flex min-h-11 items-center rounded-full border border-border-strong px-4 text-sm font-medium transition-colors hover:bg-surface-2 disabled:pointer-events-none disabled:opacity-40"
              >
                {p.label}
              </button>
            );
          })}
        </div>
      ) : null}
      <MonthGrid
        cursor={cursor}
        onCursorChange={setCursor}
        onSelect={pick}
        min={min}
        max={max}
        label="Pilih rentang bulan"
        isSelected={(m) => m === shown.from || m === shown.to}
        isInRange={(m) => m > shown.from && m < shown.to}
      />
      <p role="status" className={error ? "mt-2 text-sm font-medium text-danger" : "mt-2 text-sm text-muted"}>
        {error ?? (anchor ? `Mulai ${formatMonthShort(anchor)}. Pilih bulan akhir.` : "Pilih bulan awal, lalu bulan akhir.")}
      </p>
    </div>
  );
}
