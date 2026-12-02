"use client";

import { cn } from "@/lib/utils";

export const PLAN_EMOJIS = ["🏝️", "🏠", "🚗", "✈️", "🎓", "💍", "📱", "🎉", "🏍️", "🎁"];
export const PLAN_COLORS = ["#22C55E", "#3B82F6", "#8B5CF6", "#EC4899", "#F97316", "#EAB308", "#14B8A6", "#64748B"];

function Group({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div role="group" aria-label={label} className="space-y-1.5">
      <p className="text-sm font-medium text-text">{label}</p>
      <div className="flex flex-wrap gap-2">{children}</div>
    </div>
  );
}

const optionClass = "inline-flex size-11 items-center justify-center rounded-xl border transition-colors";

export function EmojiPicker({ value, onChange }: { value: string | null; onChange: (v: string | null) => void }) {
  const options = value && !PLAN_EMOJIS.includes(value) ? [value, ...PLAN_EMOJIS] : PLAN_EMOJIS;
  return (
    <Group label="Emoji">
      {options.map((e) => (
        <button
          key={e}
          type="button"
          aria-label={`Emoji ${e}`}
          aria-pressed={value === e}
          onClick={() => onChange(value === e ? null : e)}
          className={cn(optionClass, "text-xl", value === e ? "border-accent bg-accent-soft" : "border-border-strong bg-surface-2 hover:bg-surface-3")}
        >
          <span aria-hidden>{e}</span>
        </button>
      ))}
    </Group>
  );
}

export function ColorPicker({ value, onChange }: { value: string | null; onChange: (v: string | null) => void }) {
  const options = value && !PLAN_COLORS.some((c) => c.toLowerCase() === value.toLowerCase()) ? [value, ...PLAN_COLORS] : PLAN_COLORS;
  return (
    <Group label="Warna">
      {options.map((c) => {
        const on = value?.toLowerCase() === c.toLowerCase();
        return (
          <button
            key={c}
            type="button"
            aria-label={`Warna ${c}`}
            aria-pressed={on}
            onClick={() => onChange(on ? null : c)}
            className={cn(optionClass, on ? "border-accent" : "border-border-strong hover:bg-surface-2")}
          >
            <span aria-hidden className="size-6 rounded-full" style={{ backgroundColor: c }} />
          </button>
        );
      })}
    </Group>
  );
}
