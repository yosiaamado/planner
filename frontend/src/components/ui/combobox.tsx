"use client";

import { Check, Search } from "lucide-react";
import { useEffect, useId, useMemo, useState } from "react";
import { cn } from "@/lib/utils";
import { useMediaQuery } from "@/lib/use-media-query";
import { PickerSurface } from "./picker-surface";
import type { SelectGroup, SelectOption, SelectProps } from "./select";

export type ComboboxProps = SelectProps & { searchPlaceholder?: string; emptyText?: string; title?: string };

function fold(s: string): string {
  return s.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();
}

function matches(o: SelectOption, q: string): boolean {
  if (!q) return true;
  return [o.label, ...(o.keywords ?? [])].some((t) => fold(t).includes(q));
}

export function Combobox({ value, onValueChange, options, groups, searchPlaceholder = "Cari…", emptyText = "Tidak ditemukan", title, placeholder, ...fieldProps }: ComboboxProps) {
  const all = useMemo(() => [...options, ...(groups?.flatMap((g) => g.options) ?? [])], [options, groups]);
  const selected = all.find((o) => o.value === value);
  return (
    <PickerSurface title={title ?? fieldProps["aria-label"] ?? placeholder ?? "Pilih"} display={selected?.label ?? null} fieldProps={{ ...fieldProps, placeholder }}>
      {({ close }) => (
        <ComboList
          options={options}
          groups={groups}
          value={value}
          searchPlaceholder={searchPlaceholder}
          emptyText={emptyText}
          onPick={(v) => {
            onValueChange(v);
            close();
          }}
        />
      )}
    </PickerSurface>
  );
}

function ComboList({
  options,
  groups,
  value,
  searchPlaceholder,
  emptyText,
  onPick,
}: {
  options: SelectOption[];
  groups?: SelectGroup[];
  value: string | null;
  searchPlaceholder: string;
  emptyText: string;
  onPick: (v: string) => void;
}) {
  const uid = useId();
  const wide = useMediaQuery("(min-width: 640px)");
  const [query, setQuery] = useState("");
  const [activeValue, setActiveValue] = useState<string | null>(value);
  const q = fold(query.trim());

  const shown = useMemo(() => {
    const plain = options.filter((o) => matches(o, q));
    const grouped = (groups ?? []).map((g) => ({ label: g.label, options: g.options.filter((o) => matches(o, q)) })).filter((g) => g.options.length > 0);
    return { plain, grouped };
  }, [options, groups, q]);
  const flat = useMemo(() => [...shown.plain, ...shown.grouped.flatMap((g) => g.options)].filter((o) => !o.disabled), [shown]);
  const active = flat[Math.max(0, flat.findIndex((o) => o.value === activeValue))];
  const optionId = (v: string) => `${uid}-${v.replace(/\W/g, "_")}`;

  useEffect(() => {
    if (active) document.getElementById(`${uid}-${active.value.replace(/\W/g, "_")}`)?.scrollIntoView({ block: "nearest" });
  }, [active, uid]);

  function onKeyDown(e: React.KeyboardEvent) {
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      if (!flat.length) return;
      const i = flat.indexOf(active);
      setActiveValue(flat[(i + (e.key === "ArrowDown" ? 1 : -1) + flat.length) % flat.length].value);
    } else if (e.key === "Enter" && active) {
      e.preventDefault();
      onPick(active.value);
    }
  }

  function row(o: SelectOption) {
    return (
      <div
        key={o.value}
        id={optionId(o.value)}
        role="option"
        aria-selected={o.value === value}
        aria-disabled={o.disabled || undefined}
        onMouseDown={(e) => e.preventDefault()}
        onClick={() => !o.disabled && onPick(o.value)}
        onPointerMove={() => !o.disabled && setActiveValue(o.value)}
        className={cn("relative flex min-h-11 cursor-pointer items-center rounded-xl py-2 pl-3 pr-9 text-sm", active?.value === o.value && "bg-surface-2", o.disabled && "cursor-not-allowed opacity-50")}
      >
        <span className="min-w-0">
          <span className="block">{o.label}</span>
          {o.description ? <span className="block text-xs text-muted">{o.description}</span> : null}
        </span>
        {o.value === value ? <Check className="absolute right-3 size-4 text-accent-text" aria-hidden /> : null}
      </div>
    );
  }

  const count = shown.plain.length + shown.grouped.reduce((n, g) => n + g.options.length, 0);
  return (
    <div>
      <div className="relative">
        <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted" aria-hidden />
        <input
          data-autofocus={wide ? "" : undefined}
          role="combobox"
          aria-expanded
          aria-controls={`${uid}-list`}
          aria-activedescendant={active ? optionId(active.value) : undefined}
          aria-autocomplete="list"
          aria-label={searchPlaceholder}
          autoComplete="off"
          value={query}
          onChange={(e) => setQuery(e.target.value)}
          onKeyDown={onKeyDown}
          placeholder={searchPlaceholder}
          className="block min-h-11 w-full rounded-xl border border-border-strong bg-surface-2 pl-9 pr-3 text-base text-text placeholder:text-muted/70 focus-visible:outline-2 sm:text-sm"
        />
      </div>
      <div id={`${uid}-list`} role="listbox" aria-label="Pilihan" data-autofocus={wide ? undefined : ""} tabIndex={wide ? undefined : -1} className="mt-2 max-h-64 overflow-y-auto focus:outline-none">
        {shown.plain.map(row)}
        {shown.grouped.map((g) => (
          <div key={g.label} role="group" aria-label={g.label}>
            <div aria-hidden className="px-3 pb-1 pt-2 text-xs font-medium text-muted">
              {g.label}
            </div>
            {g.options.map(row)}
          </div>
        ))}
      </div>
      {count === 0 ? (
        <p role="status" className="px-3 py-4 text-center text-sm text-muted">
          {emptyText}
        </p>
      ) : (
        <p role="status" className="sr-only">{`${count} pilihan`}</p>
      )}
    </div>
  );
}
