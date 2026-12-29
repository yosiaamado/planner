import { Field, Input } from "./field";

/** Day of the month a bill falls due. Empty (`null`) means no reminder; anything outside 1–31 cannot be typed. */
export function DueDayField({ value, onChange, hint }: { value: number | null; onChange: (v: number | null) => void; hint: string }) {
  return (
    <Field label="Tanggal jatuh tempo (opsional)" hint={hint}>
      {(p) => (
        <Input
          {...p}
          inputMode="numeric"
          autoComplete="off"
          placeholder="1 sampai 31"
          value={value ?? ""}
          onChange={(e) => {
            const day = Number(e.target.value.replace(/\D/g, ""));
            if (day <= 31) onChange(day || null);
          }}
        />
      )}
    </Field>
  );
}
