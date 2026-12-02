"use client";

import { useEffect, useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Field, Input } from "@/components/ui/field";
import { MoneyField } from "@/components/ui/money-field";
import { SegmentedControl } from "@/components/ui/segmented-control";
import { ApiError, describeError } from "@/lib/api/errors";
import { useCreateJoinPlanEntry } from "@/lib/api/join-plans";
import { formatRupiah } from "@/lib/format";
import { parseNominal } from "@/lib/nominal-input";

const MAX = 1_000_000_000_000;

type Errors = Partial<Record<"nominal" | "keterangan", string>>;

// crypto.randomUUID is undefined on non-HTTPS origins.
function newKey() {
  if (typeof crypto.randomUUID === "function") return crypto.randomUUID();
  const b = crypto.getRandomValues(new Uint8Array(16));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  const h = Array.from(b, (x) => x.toString(16).padStart(2, "0")).join("");
  return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20)}`;
}

export function JoinPlanEntryInline({ planId, onDone, onCancel }: { planId: string; onDone: () => void; onCancel: () => void }) {
  const create = useCreateJoinPlanEntry(planId);
  const formRef = useRef<HTMLFormElement>(null);
  const key = useRef<string | null>(null);
  const [tipe, setTipe] = useState<"setor" | "tarik">("setor");
  const [nominal, setNominal] = useState("");
  const [keterangan, setKeterangan] = useState("");
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  useEffect(() => {
    formRef.current?.querySelector<HTMLInputElement>("input[inputmode='numeric']")?.focus();
  }, []);

  function submit(ev: React.FormEvent) {
    ev.preventDefault();
    if (create.isPending) return;
    const n = parseNominal(nominal);
    const next: Errors = {};
    if (n === null || n < 1 || n > MAX) next.nominal = "Isi nominal yang valid.";
    setErrors(next);
    setFormError(null);
    setNotice(null);
    if (next.nominal) return;
    const note = keterangan.trim();
    create.mutate(
      { tipe, nominal: n as number, idempotencyKey: (key.current ??= newKey()), ...(note ? { keterangan: note } : {}) },
      {
        onSuccess: (res) => {
          key.current = null;
          if (res.tipe !== tipe || res.nominal !== n) {
            // Idempotent replay: the server returned the earlier entry, not the one just typed.
            setNominal("");
            setNotice(`Catatan sebelumnya sudah tersimpan: ${res.tipe === "setor" ? "Setor" : "Tarik"} ${formatRupiah(res.nominal)}. Periksa riwayat sebelum mencatat lagi.`);
            return;
          }
          toast.success(tipe === "setor" ? "Setoran dicatat" : "Penarikan dicatat");
          onDone();
        },
        onError: (err) => {
          if (err instanceof ApiError && err.errors) {
            const mapped: Errors = {};
            for (const k of ["nominal", "keterangan"] as const) if (err.errors[k]?.[0]) mapped[k] = err.errors[k][0];
            setErrors(mapped);
            if (Object.keys(mapped).length > 0) return;
          }
          setFormError(describeError(err));
        },
      },
    );
  }

  function cancel() {
    key.current = null;
    onCancel();
  }

  return (
    <form ref={formRef} onSubmit={submit} noValidate aria-label="Setor / Tarik" className="space-y-4 rounded-2xl border border-border bg-surface p-5 shadow-card">
      <div>
        <h2 className="text-base font-semibold">{tipe === "setor" ? "Setor ke Join Plan" : "Tarik dari Join Plan"}</h2>
        <p className="text-sm text-muted">Setoran dipindahkan dari saldo utama, penarikan mengembalikannya. Dicatat dengan tanggal hari ini.</p>
      </div>
      <SegmentedControl
        label="Jenis catatan"
        value={tipe}
        onChange={setTipe}
        options={[
          { value: "setor", label: "Setor" },
          { value: "tarik", label: "Tarik" },
        ]}
      />
      <MoneyField label="Nominal" value={nominal} onChange={setNominal} error={errors.nominal} />
      <Field label="Keterangan (opsional)" error={errors.keterangan}>
        {(p) => <Input {...p} maxLength={200} autoComplete="off" value={keterangan} onChange={(e) => setKeterangan(e.target.value)} />}
      </Field>
      {/* Messages sit next to the buttons so they are on screen right after Simpan. */}
      {notice ? (
        <div role="status" className="rounded-lg bg-surface-2 px-3 py-2.5 text-sm font-medium">
          {notice}
        </div>
      ) : null}
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}
      <div className="flex gap-3">
        <Button variant="secondary" className="flex-1" onClick={cancel} disabled={create.isPending}>
          Batal
        </Button>
        <Button type="submit" className="flex-1" disabled={create.isPending}>
          {create.isPending ? "Menyimpan…" : "Simpan"}
        </Button>
      </div>
    </form>
  );
}
