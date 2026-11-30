"use client";

import { Field, Input, Select } from "@/components/ui/field";
import { formatMonth } from "@/lib/month";
import { formatNominalInput, parseNominal } from "@/lib/nominal-input";

export function MoneyField({
  label,
  value,
  onChange,
  hint,
  placeholder = "0",
}: {
  label: string;
  value: number | null;
  onChange: (v: number | null) => void;
  hint?: string;
  placeholder?: string;
}) {
  return (
    <Field label={label} hint={hint}>
      {(p) => (
        <div className="relative">
          <span aria-hidden className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-sm font-medium text-muted">
            Rp
          </span>
          <Input {...p} inputMode="numeric" autoComplete="off" placeholder={placeholder} className="pl-10 tabular-nums" value={formatNominalInput(value)} onChange={(e) => onChange(parseNominal(e.target.value))} />
        </div>
      )}
    </Field>
  );
}

export function MonthField({ label, value, onChange, options }: { label: string; value: string; onChange: (v: string) => void; options: string[] }) {
  const all = options.includes(value) ? options : [value, ...options];
  return (
    <Field label={label}>
      {(p) => (
        <Select {...p} value={value} onChange={(e) => onChange(e.target.value)}>
          {all.map((m) => (
            <option key={m} value={m}>
              {formatMonth(m)}
            </option>
          ))}
        </Select>
      )}
    </Field>
  );
}

export function IntField({ label, value, onChange, hint }: { label: string; value: number | null; onChange: (v: number | null) => void; hint?: string }) {
  return (
    <Field label={label} hint={hint}>
      {(p) => <Input {...p} inputMode="numeric" autoComplete="off" className="tabular-nums" value={value === null ? "" : String(value)} onChange={(e) => onChange(parseNominal(e.target.value))} />}
    </Field>
  );
}
