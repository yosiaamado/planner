"use client";

import { Search, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Field, Input } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import type { Platform } from "@/lib/api/platforms";
import type { Jenis, Month } from "@/lib/api/types";
import { JENIS_LABEL, JENIS_ORDER } from "@/lib/api/types";
import { formatMonth } from "@/lib/month";

// Radix Select reserves "" for "no value", so the "all" choice travels as a sentinel.
const ALL = "__semua";

export type TransactionFilterValue = { bulan: Month | ""; platformId: string; jenis: Jenis | ""; q: string };

export function TransactionFilterBar({
  value,
  onChange,
  onSearchChange,
  searchText,
  platforms,
  months,
  activeCount,
  onClear,
}: {
  value: TransactionFilterValue;
  onChange: (patch: Partial<TransactionFilterValue>) => void;
  onSearchChange: (text: string) => void;
  searchText: string;
  platforms: Platform[];
  months: Month[];
  activeCount: number;
  onClear: () => void;
}) {
  return (
    <Card as="div" className="space-y-3 p-4 sm:p-5">
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <div className="sm:col-span-2 lg:col-span-1">
        <Field label="Cari keterangan">
          {(p) => (
            <div className="relative">
              <Search aria-hidden className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted" />
              <Input {...p} type="search" autoComplete="off" className="pl-9" value={searchText} onChange={(e) => onSearchChange(e.target.value)} />
            </div>
          )}
        </Field>
        </div>
        <Field label="Bulan anggaran">
          {(p) => (
            <Select
              {...p}
              value={value.bulan || ALL}
              onValueChange={(v) => onChange({ bulan: v === ALL ? "" : v })}
              options={[{ value: ALL, label: "Semua bulan" }, ...months.map((m) => ({ value: m, label: formatMonth(m) }))]}
            />
          )}
        </Field>
        <Field label="Platform">
          {(p) => (
            <Select
              {...p}
              value={value.platformId || ALL}
              onValueChange={(v) => onChange({ platformId: v === ALL ? "" : v })}
              options={[{ value: ALL, label: "Semua platform" }, ...platforms.map((pl) => ({ value: pl.id, label: `${pl.name}${pl.isActive ? "" : " (diarsipkan)"}` }))]}
            />
          )}
        </Field>
        <Field label="Jenis">
          {(p) => (
            <Select
              {...p}
              value={value.jenis || ALL}
              onValueChange={(v) => onChange({ jenis: v === ALL ? "" : (v as Jenis) })}
              options={[{ value: ALL, label: "Semua jenis" }, ...JENIS_ORDER.map((j) => ({ value: j, label: JENIS_LABEL[j] }))]}
            />
          )}
        </Field>
      </div>
      {activeCount > 0 ? (
        <div className="flex items-center justify-between gap-3">
          <p className="text-sm text-muted">{activeCount} filter aktif</p>
          <Button variant="ghost" onClick={onClear}>
            <X className="size-4" aria-hidden />
            Hapus filter
          </Button>
        </div>
      ) : null}
    </Card>
  );
}
