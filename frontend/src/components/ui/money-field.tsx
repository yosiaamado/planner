import { Field, Input } from "@/components/ui/field";
import { maskNominal } from "@/lib/nominal-input";

export function MoneyField({
  id,
  label,
  value,
  onChange,
  error,
  hint,
  "aria-label": ariaLabel,
}: {
  id?: string;
  label: string;
  value: string;
  onChange: (masked: string) => void;
  error?: string;
  hint?: string;
  "aria-label"?: string;
}) {
  return (
    <Field id={id} label={label} error={error} hint={hint}>
      {(p) => (
        <div className="relative">
          <span aria-hidden className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-sm font-medium text-muted">
            Rp
          </span>
          <Input {...p} aria-label={ariaLabel} inputMode="numeric" autoComplete="off" placeholder="0" className="pl-10 tabular-nums" value={value} onChange={(e) => onChange(maskNominal(e.target.value))} />
        </div>
      )}
    </Field>
  );
}
