"use client";

import { useState } from "react";
import type { Month } from "@/lib/api/types";
import { clampMonth, formatMonth, monthOf, todayJakarta } from "@/lib/month";
import { MonthGrid } from "./month-grid";
import { PickerSurface, type PickerFieldProps } from "./picker-surface";

export type MonthPickerProps = PickerFieldProps & {
  value: Month | null;
  onValueChange: (m: Month) => void;
  min?: Month;
  max?: Month;
  clearable?: boolean;
  onClear?: () => void;
  title?: string;
};

export function MonthPicker({ value, onValueChange, min, max, clearable, onClear, title = "Pilih bulan", ...fieldProps }: MonthPickerProps) {
  return (
    <PickerSurface title={title} display={value ? formatMonth(value) : null} fieldProps={fieldProps}>
      {({ close }) => (
        <Panel
          value={value}
          min={min}
          max={max}
          onPick={(m) => {
            onValueChange(m);
            close();
          }}
          onClear={
            clearable && value
              ? () => {
                  onClear?.();
                  close();
                }
              : undefined
          }
        />
      )}
    </PickerSurface>
  );
}

function Panel({ value, min, max, onPick, onClear }: { value: Month | null; min?: Month; max?: Month; onPick: (m: Month) => void; onClear?: () => void }) {
  const [cursor, setCursor] = useState<Month>(() => clampMonth(value ?? monthOf(todayJakarta()), min, max));
  return (
    <div>
      <MonthGrid cursor={cursor} onCursorChange={setCursor} onSelect={onPick} min={min} max={max} isSelected={(m) => m === value} label="Pilih bulan" />
      {onClear ? (
        <button type="button" onClick={onClear} className="mt-2 inline-flex min-h-11 w-full items-center justify-center rounded-xl text-sm font-medium text-muted transition-colors hover:bg-surface-2 hover:text-text">
          Hapus pilihan
        </button>
      ) : null}
    </div>
  );
}
