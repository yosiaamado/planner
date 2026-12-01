"use client";

import { Search, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Field, Input, Select } from "@/components/ui/field";
import type { Platform } from "@/lib/api/platforms";
import type { Jenis, Month } from "@/lib/api/types";
import { JENIS_LABEL, JENIS_ORDER } from "@/lib/api/types";
import { formatMonth } from "@/lib/month";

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
            <Select {...p} value={value.bulan} onChange={(e) => onChange({ bulan: e.target.value })}>
              <option value="">Semua bulan</option>
              {months.map((m) => <option key={m} value={m}>{formatMonth(m)}</option>)}
            </Select>
          )}
        </Field>
        <Field label="Platform">
          {(p) => (
            <Select {...p} value={value.platformId} onChange={(e) => onChange({ platformId: e.target.value })}>
              <option value="">Semua platform</option>
              {platforms.map((pl) => <option key={pl.id} value={pl.id}>{pl.name}{pl.isActive ? "" : " (diarsipkan)"}</option>)}
            </Select>
          )}
        </Field>
        <Field label="Jenis">
          {(p) => (
            <Select {...p} value={value.jenis} onChange={(e) => onChange({ jenis: e.target.value as Jenis | "" })}>
              <option value="">Semua jenis</option>
              {JENIS_ORDER.map((j) => <option key={j} value={j}>{JENIS_LABEL[j]}</option>)}
            </Select>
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
