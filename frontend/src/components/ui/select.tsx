"use client";

import * as RS from "@radix-ui/react-select";
import { Check, ChevronDown } from "lucide-react";
import { cn } from "@/lib/utils";
import { inputClass } from "./field";
import type { PickerFieldProps } from "./picker-surface";

export type SelectOption = { value: string; label: string; description?: string; disabled?: boolean; keywords?: string[] };
export type SelectGroup = { label: string; options: SelectOption[] };

export type SelectProps = PickerFieldProps & {
  value: string | null;
  onValueChange: (v: string) => void;
  options: SelectOption[];
  groups?: SelectGroup[];
};

export function Select({ value, onValueChange, options, groups, placeholder, className, disabled, ...aria }: SelectProps) {
  return (
    <RS.Root value={value ?? ""} onValueChange={onValueChange} disabled={disabled}>
      <RS.Trigger
        {...aria}
        className={cn(inputClass, "inline-flex items-center justify-between gap-2 text-left data-placeholder:text-muted disabled:cursor-not-allowed disabled:opacity-60", className)}
      >
        <RS.Value placeholder={placeholder ?? "Pilih"} className="min-w-0 flex-1 truncate" />
        <RS.Icon>
          <ChevronDown className="size-4 shrink-0 text-muted" aria-hidden />
        </RS.Icon>
      </RS.Trigger>
      <RS.Portal>
        <RS.Content
          position="popper"
          sideOffset={6}
          collisionPadding={8}
          className="anim-overlay z-50 max-h-(--radix-select-content-available-height) min-w-(--radix-select-trigger-width) max-w-[min(24rem,calc(100vw-1rem))] overflow-hidden rounded-2xl border border-border-strong bg-surface text-text shadow-xl"
        >
          <RS.Viewport className="p-1">
            {options.map((o) => (
              <Item key={o.value} o={o} />
            ))}
            {groups?.map((g) => (
              <RS.Group key={g.label}>
                <RS.Label className="px-3 pb-1 pt-2 text-xs font-medium text-muted">{g.label}</RS.Label>
                {g.options.map((o) => (
                  <Item key={o.value} o={o} />
                ))}
              </RS.Group>
            ))}
          </RS.Viewport>
        </RS.Content>
      </RS.Portal>
    </RS.Root>
  );
}

function Item({ o }: { o: SelectOption }) {
  return (
    // outline-none is fine: Radix's data-highlighted background is the focus indicator.
    <RS.Item
      value={o.value}
      disabled={o.disabled}
      className="relative flex min-h-11 cursor-pointer select-none items-center gap-2 rounded-xl py-2 pl-3 pr-9 text-sm outline-none data-disabled:cursor-not-allowed data-disabled:opacity-50 data-highlighted:bg-surface-2"
    >
      <span className="min-w-0 wrap-break-word">
        <RS.ItemText>{o.label}</RS.ItemText>
        {o.description ? <span className="block text-xs text-muted">{o.description}</span> : null}
      </span>
      <RS.ItemIndicator className="absolute right-3 inline-flex">
        <Check className="size-4 text-accent-text" aria-hidden />
      </RS.ItemIndicator>
    </RS.Item>
  );
}
