"use client";

import { Check } from "lucide-react";
import type { DailyCategory } from "@/lib/api/daily";
import { cn } from "@/lib/utils";
import { CategoryIcon } from "./category-icon";

export function CategoryChips({
  categories,
  value,
  onChange,
  label,
}: {
  categories: DailyCategory[];
  value: string | null;
  onChange: (id: string) => void;
  label: string;
}) {
  return (
    <div role="group" aria-label={label} className="flex flex-wrap gap-2">
      {categories.map((c) => {
        const on = c.id === value;
        return (
          <button
            key={c.id}
            type="button"
            aria-pressed={on}
            onClick={() => onChange(c.id)}
            className={cn(
              "inline-flex min-h-11 items-center gap-2 rounded-full border py-1 pl-1 pr-3.5 text-sm transition-[background-color,border-color,transform] duration-150 active:scale-95",
              on ? "border-accent bg-accent-soft font-semibold text-text" : "border-border-strong bg-surface-2 text-muted hover:text-text",
            )}
          >
            <CategoryIcon icon={c.icon} warna={c.warna} className="size-8 [&_svg]:size-4" />
            <span className="max-w-32 truncate">{c.name}</span>
            {on ? <Check className="-mr-1 size-4 text-accent-text" aria-hidden /> : null}
          </button>
        );
      })}
    </div>
  );
}
