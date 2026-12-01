"use client";

import { Delete } from "lucide-react";
import { cn } from "@/lib/utils";

export const MAX_DIGITS = 12;

export function applyKey(digits: string, key: string): string {
  if (key === "back") return digits.slice(0, -1);
  const next = digits + key;
  const trimmed = next.replace(/^0+/, "");
  return trimmed.length > MAX_DIGITS ? digits : trimmed;
}

const KEYS = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "000", "0", "back"] as const;

export function AmountKeypad({ digits, onChange }: { digits: string; onChange: (next: string) => void }) {
  return (
    <div role="group" aria-label="Tombol angka" className="grid grid-cols-3 gap-1.5">
      {KEYS.map((k) => (
        <button
          key={k}
          type="button"
          aria-label={k === "back" ? "Hapus angka" : undefined}
          disabled={k === "back" && digits === ""}
          onClick={() => onChange(applyKey(digits, k))}
          className={cn(
            "inline-flex h-12 touch-manipulation select-none items-center justify-center rounded-2xl text-xl font-semibold tabular-nums transition-[background-color,transform] duration-100 active:scale-95 active:bg-surface-3 disabled:opacity-40",
            k === "back" ? "text-muted" : "bg-surface-2 text-text hover:bg-surface-3",
          )}
        >
          {k === "back" ? <Delete className="size-6" aria-hidden /> : k}
        </button>
      ))}
    </div>
  );
}
