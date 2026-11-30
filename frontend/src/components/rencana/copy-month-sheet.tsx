"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Field, Select } from "@/components/ui/field";
import { Sheet } from "@/components/ui/sheet";
import { describePlanError, useCopyMonth } from "@/lib/api/plans";
import type { Month } from "@/lib/api/types";
import { formatMonth } from "@/lib/month";

export function CopyMonthSheet({ open, onOpenChange, months }: { open: boolean; onOpenChange: (o: boolean) => void; months: Month[] }) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange} title="Salin rencana bulan" description="Menyalin rencana manual. Cicilan pinjaman tidak ikut disalin.">
      <CopyForm months={months} onDone={() => onOpenChange(false)} />
    </Sheet>
  );
}

function CopyForm({ months, onDone }: { months: Month[]; onDone: () => void }) {
  const copy = useCopyMonth();
  const [source, setSource] = useState(months[0]);
  const [target, setTarget] = useState(months[1] ?? months[0]);
  const [overwrite, setOverwrite] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (copy.isPending) return;
    if (source === target) return setError("Bulan sumber dan tujuan harus berbeda.");
    setError(null);
    setFormError(null);
    copy.mutate(
      { sourceMonth: source, targetMonth: target, overwrite },
      {
        onSuccess: (r) => {
          toast.success(`${r.copied} rencana disalin${r.skipped ? `, ${r.skipped} dilewati` : ""}`);
          onDone();
        },
        onError: (e) => setFormError(describePlanError(e)),
      },
    );
  }

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-4">
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}
      <Field label="Salin dari" >
        {(p) => (
          <Select {...p} value={source} onChange={(e) => setSource(e.target.value)}>
            {months.map((m) => <option key={m} value={m}>{formatMonth(m)}</option>)}
          </Select>
        )}
      </Field>
      <Field label="Ke bulan" error={error ?? undefined}>
        {(p) => (
          <Select {...p} value={target} onChange={(e) => setTarget(e.target.value)}>
            {months.map((m) => <option key={m} value={m}>{formatMonth(m)}</option>)}
          </Select>
        )}
      </Field>
      <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm">
        <input type="checkbox" className="size-5 accent-(--accent)" checked={overwrite} onChange={(e) => setOverwrite(e.target.checked)} />
        Timpa nilai yang sudah ada
      </label>
      <Button type="submit" className="w-full" disabled={copy.isPending}>
        {copy.isPending ? "Menyalin…" : "Salin rencana"}
      </Button>
    </form>
  );
}
