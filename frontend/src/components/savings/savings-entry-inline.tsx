"use client";

import { useEffect, useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DatePicker } from "@/components/ui/date-picker";
import { Field, Input } from "@/components/ui/field";
import { MoneyField } from "@/components/ui/money-field";
import { SegmentedControl } from "@/components/ui/segmented-control";
import { ApiError, describeError } from "@/lib/api/errors";
import { useCreateSavingsEntry, type SavingsTipe } from "@/lib/api/savings";
import { todayJakarta } from "@/lib/month";
import { parseNominal } from "@/lib/nominal-input";

const MAX = 1_000_000_000_000;

type Errors = Partial<Record<"tanggal" | "nominal" | "keterangan", string>>;

export function SavingsEntryInline({ onDone, onCancel }: { onDone: () => void; onCancel: () => void }) {
  const create = useCreateSavingsEntry();
  const today = todayJakarta();
  const formRef = useRef<HTMLFormElement>(null);
  const [tipe, setTipe] = useState<SavingsTipe>("setor");
  const [tanggal, setTanggal] = useState(today);
  const [nominal, setNominal] = useState("");
  const [keterangan, setKeterangan] = useState("");
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);

  useEffect(() => {
    formRef.current?.querySelector<HTMLInputElement>("input[inputmode='numeric']")?.focus();
  }, []);

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (create.isPending) return;
    const n = parseNominal(nominal);
    const next: Errors = {};
    if (n === null || n < 1 || n > MAX) next.nominal = "Isi nominal yang valid.";
    setErrors(next);
    setFormError(null);
    if (next.nominal) return;
    const note = keterangan.trim();
    create.mutate(
      { tanggal, tipe, nominal: n as number, ...(note ? { keterangan: note } : {}) },
      {
        onSuccess: () => {
          toast.success(tipe === "setor" ? "Setoran dicatat" : "Penarikan dicatat");
          onDone();
        },
        onError: (err) => {
          if (err instanceof ApiError && err.errors) {
            const mapped: Errors = {};
            for (const k of ["tanggal", "nominal", "keterangan"] as const) if (err.errors[k]?.[0]) mapped[k] = err.errors[k][0];
            setErrors(mapped);
            if (Object.keys(mapped).length > 0) return;
          }
          setFormError(describeError(err));
        },
      },
    );
  }

  return (
    <form
      ref={formRef}
      onSubmit={onSubmit}
      noValidate
      aria-label="Tambah setor/tarik"
      className="space-y-4 rounded-2xl border border-border bg-surface p-5 shadow-card"
    >
      <div>
        <h2 className="text-base font-semibold">{tipe === "setor" ? "Setor ke tabungan" : "Tarik dari tabungan"}</h2>
        <p className="text-sm text-muted">Setoran memindahkan uang dari saldo utama, penarikan mengembalikannya.</p>
      </div>
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}
      <SegmentedControl
        label="Jenis catatan"
        value={tipe}
        onChange={setTipe}
        options={[
          { value: "setor", label: "Setor" },
          { value: "tarik", label: "Tarik" },
        ]}
      />
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Tanggal" error={errors.tanggal}>
          {(p) => <DatePicker {...p} value={tanggal} max={today} onValueChange={setTanggal} />}
        </Field>
        <MoneyField label="Nominal" value={nominal} onChange={setNominal} error={errors.nominal} />
      </div>
      <Field label="Keterangan (opsional)" error={errors.keterangan}>
        {(p) => <Input {...p} maxLength={200} autoComplete="off" value={keterangan} onChange={(e) => setKeterangan(e.target.value)} />}
      </Field>
      <div className="flex gap-3">
        <Button variant="secondary" className="flex-1" onClick={onCancel} disabled={create.isPending}>
          Batal
        </Button>
        <Button type="submit" className="flex-1" disabled={create.isPending}>
          {create.isPending ? "Menyimpan…" : "Simpan"}
        </Button>
      </div>
    </form>
  );
}
