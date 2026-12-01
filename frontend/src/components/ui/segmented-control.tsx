"use client";

import { useRef } from "react";
import { cn } from "@/lib/utils";

export type SegmentOption<T extends string> = { value: T; label: string; icon?: React.ReactNode; iconOnly?: boolean };

export function SegmentedControl<T extends string>({
  options,
  value,
  onChange,
  label,
  className,
}: {
  options: SegmentOption<T>[];
  value: T;
  onChange: (v: T, el: HTMLButtonElement) => void;
  label: string;
  className?: string;
}) {
  const refs = useRef<(HTMLButtonElement | null)[]>([]);

  function onKeyDown(e: React.KeyboardEvent, i: number) {
    const step = e.key === "ArrowRight" || e.key === "ArrowDown" ? 1 : e.key === "ArrowLeft" || e.key === "ArrowUp" ? -1 : 0;
    if (!step) return;
    e.preventDefault();
    const next = (i + step + options.length) % options.length;
    const el = refs.current[next];
    if (!el) return;
    el.focus();
    onChange(options[next].value, el);
  }

  return (
    <div role="radiogroup" aria-label={label} className={cn("inline-flex items-center gap-1 rounded-full border border-border bg-surface-2 p-1", className)}>
      {options.map((o, i) => {
        const on = o.value === value;
        return (
          <button
            key={o.value}
            ref={(el) => {
              refs.current[i] = el;
            }}
            type="button"
            role="radio"
            aria-checked={on}
            aria-label={o.iconOnly ? o.label : undefined}
            tabIndex={on ? 0 : -1}
            onClick={(e) => onChange(o.value, e.currentTarget)}
            onKeyDown={(e) => onKeyDown(e, i)}
            className={cn(
              "inline-flex items-center justify-center gap-1.5 rounded-full text-sm font-medium transition-[background-color,color,transform] duration-150 active:scale-95",
              o.iconOnly ? "size-11" : "h-11 px-3",
              on ? "bg-accent text-accent-fg" : "text-muted hover:text-text",
            )}
          >
            {o.icon}
            {o.iconOnly ? null : o.label}
          </button>
        );
      })}
    </div>
  );
}
