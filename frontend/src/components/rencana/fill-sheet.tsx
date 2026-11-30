"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Field, Input, Select } from "@/components/ui/field";
import { Sheet } from "@/components/ui/sheet";
import { describePlanError, useFillPlan } from "@/lib/api/plans";
import type { PlanGroup } from "@/lib/api/plans";
import { JENIS_LABEL, type Month } from "@/lib/api/types";
import { formatMonth, formatMonthShort } from "@/lib/month";
import { maskNominal, parseNominal } from "@/lib/nominal-input";

export function FillSheet({ open, onOpenChange, groups, months }: { open: boolean; onOpenChange: (o: boolean) => void; groups: PlanGroup[]; months: Month[] }) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange} title="Isi rencana berulang" description="Isi satu platform dengan nominal yang sama untuk beberapa bulan.">
      <FillForm groups={groups} months={months} onDone={() => onOpenChange(false)} />
    </Sheet>
  );
}

function FillForm({ groups, months, onDone }: { groups: PlanGroup[]; months: Month[]; onDone: () => void }) {
  const fill = useFillPlan();
  const active = groups.map((g) => ({ ...g, platforms: g.platforms.filter((p) => p.isActive) })).filter((g) => g.platforms.length > 0);
  const [platformId, setPlatformId] = useState("");
  const [from, setFrom] = useState(months[0]);
  const [to, setTo] = useState(months[months.length - 1]);
  const [text, setText] = useState("");
  const [onlyEmpty, setOnlyEmpty] = useState(false);
  const [errors, setErrors] = useState<Partial<Record<"platform" | "range" | "nominal", string>>>({});
  const [formError, setFormError] = useState<string | null>(null);

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (fill.isPending) return;
    const e: typeof errors = {};
    const nominal = parseNominal(text);
    if (!platformId) e.platform = "Pilih platform.";
    if (from > to) e.range = "Bulan awal tidak boleh setelah bulan akhir.";
    if (nominal === null || nominal > 1_000_000_000_000) e.nominal = "Isi nominal yang valid.";
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length > 0) return;
    fill.mutate(
      { platformId, from, to, nominal: nominal as number, onlyEmpty },
      {
        onSuccess: (r) => {
          toast.success(`${r.updated} bulan diisi${r.skipped ? `, ${r.skipped} dilewati` : ""}`);
          onDone();
        },
        onError: (err) => setFormError(describePlanError(err)),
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
      <Field label="Platform" error={errors.platform}>
        {(p) => (
          <Select {...p} value={platformId} onChange={(e) => setPlatformId(e.target.value)}>
            <option value="">Pilih platform…</option>
            {active.map((g) => (
              <optgroup key={g.jenis} label={JENIS_LABEL[g.jenis]}>
                {g.platforms.map((pl) => (
                  <option key={pl.platformId} value={pl.platformId}>{pl.name}</option>
                ))}
              </optgroup>
            ))}
          </Select>
        )}
      </Field>
      <div className="grid grid-cols-2 gap-4">
        <Field label="Dari bulan" error={errors.range}>
          {(p) => (
            <Select {...p} value={from} onChange={(e) => setFrom(e.target.value)}>
              {months.map((m) => <option key={m} value={m}>{formatMonthShort(m)}</option>)}
            </Select>
          )}
        </Field>
        <Field label="Sampai bulan">
          {(p) => (
            <Select {...p} value={to} onChange={(e) => setTo(e.target.value)}>
              {months.map((m) => <option key={m} value={m}>{formatMonthShort(m)}</option>)}
            </Select>
          )}
        </Field>
      </div>
      <Field label="Nominal per bulan" error={errors.nominal}>
        {(p) => (
          <div className="relative">
            <span aria-hidden className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-sm font-medium text-muted">Rp</span>
            <Input {...p} inputMode="numeric" autoComplete="off" placeholder="0" className="pl-10 tabular-nums" value={text} onChange={(e) => setText(maskNominal(e.target.value))} />
          </div>
        )}
      </Field>
      <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm">
        <input type="checkbox" className="size-5 accent-(--accent)" checked={onlyEmpty} onChange={(e) => setOnlyEmpty(e.target.checked)} />
        Hanya isi bulan yang masih kosong
      </label>
      <p className="text-xs text-muted">Bulan {formatMonth(from)} sampai {formatMonth(to)}. Bulan yang dikunci pinjaman membatalkan seluruh pengisian.</p>
      <Button type="submit" className="w-full" disabled={fill.isPending}>
        {fill.isPending ? "Mengisi…" : "Isi rencana"}
      </Button>
    </form>
  );
}
