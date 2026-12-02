"use client";

import { useQueryClient } from "@tanstack/react-query";
import { Check } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DatePicker } from "@/components/ui/date-picker";
import { Field, Input } from "@/components/ui/field";
import { MoneyField } from "@/components/ui/money-field";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { deleteBalanceAdjustment, useBalanceAdjustmentPreview, useCreateBalanceAdjustment } from "@/lib/api/balance-adjustments";
import { useDashboard, type Dashboard } from "@/lib/api/dashboard";
import { ApiError, describeError } from "@/lib/api/errors";
import type { DateStr, Month } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { parseNominal } from "@/lib/nominal-input";
import { cn } from "@/lib/utils";

const MAX_NOMINAL = 1_000_000_000_000;
const FIELD = { tanggal: "adj-tanggal", saldoNyata: "adj-saldo", catatan: "adj-catatan" } as const;

type Errors = Partial<Record<keyof typeof FIELD, string>>;

export function BalanceAdjustSheet({ open, onOpenChange }: { open: boolean; onOpenChange: (open: boolean) => void }) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange} title="Sesuaikan saldo" description="Cocokkan saldo yang tercatat dengan saldo nyata di rekening Anda.">
      <SheetBody onDone={() => onOpenChange(false)} />
    </Sheet>
  );
}

function SheetBody({ onDone }: { onDone: () => void }) {
  const q = useDashboard();
  if (q.data) return <AdjustForm d={q.data} onDone={onDone} />;
  if (q.isError) {
    return (
      <div role="alert" className="space-y-3 rounded-lg bg-danger-soft p-4 text-sm text-danger">
        <p className="font-medium">Data saldo belum bisa dimuat. {describeError(q.error)}</p>
        <Button variant="secondary" onClick={() => void q.refetch()}>
          Coba lagi
        </Button>
      </div>
    );
  }
  return (
    <div className="space-y-4" aria-busy="true">
      <Skeleton className="h-11" />
      <Skeleton className="h-11" />
      <Skeleton className="h-24" />
    </div>
  );
}

function AdjustForm({ d, onDone }: { d: Dashboard; onDone: () => void }) {
  const qc = useQueryClient();
  const create = useCreateBalanceAdjustment();
  const [tanggal, setTanggal] = useState<DateStr>(
    // Decided default: today. H-1 before batas gaji would be a future date the server rejects, and after it today is
    // the freshest balance, so every case lands on today.
    () => d.today,
  );
  const [saldo, setSaldo] = useState("");
  const [catatan, setCatatan] = useState("");
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const preview = useBalanceAdjustmentPreview(tanggal);

  const saldoNyata = parseNominal(saldo);
  const tercatat = preview.data?.saldoTercatat ?? null;
  const selisih = saldoNyata !== null && tercatat !== null ? saldoNyata - tercatat : null;
  const previewError = preview.error instanceof ApiError ? (preview.error.errors?.tanggal?.[0] ?? preview.error.detail) : preview.isError ? describeError(preview.error) : undefined;

  function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (create.isPending) return;
    setFormError(null);
    const next: Errors = {};
    if (saldoNyata === null) next.saldoNyata = "Isi saldo nyata.";
    else if (saldoNyata > MAX_NOMINAL) next.saldoNyata = "Nominal terlalu besar.";
    setErrors(next);
    if (next.saldoNyata) {
      document.getElementById(FIELD.saldoNyata)?.focus();
      return;
    }
    const note = catatan.trim();
    create.mutate(
      { tanggal, saldoNyata: saldoNyata as number, ...(note ? { catatan: note } : {}) },
      {
        onSuccess: (res) => {
          onDone();
          toast.success("Saldo disesuaikan", {
            duration: 10000,
            action: {
              label: "Urungkan",
              onClick: () => {
                deleteBalanceAdjustment(qc, res.id).then(
                  () => toast("Penyesuaian dibatalkan"),
                  (err: unknown) => toast.error(describeError(err)),
                );
              },
            },
          });
        },
        onError: (err) => {
          if (err instanceof ApiError && (err.status === 409 || err.status === 422)) {
            setErrors({ tanggal: err.detail });
            document.getElementById(FIELD.tanggal)?.focus();
          } else if (err instanceof ApiError && err.errors) {
            const mapped: Errors = {};
            for (const k of Object.keys(FIELD) as (keyof Errors)[]) if (err.errors[k]?.[0]) mapped[k] = err.errors[k][0];
            setErrors(mapped);
            if (!Object.keys(mapped).length) setFormError(describeError(err));
          } else {
            setFormError(describeError(err));
          }
        },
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

      <Field id={FIELD.tanggal} label="Tanggal" error={errors.tanggal ?? previewError}>
        {(p) => (
          <DatePicker
            {...p}
            value={tanggal}
            max={d.today}
            onValueChange={(v) => {
              setTanggal(v);
              setErrors((prev) => ({ ...prev, tanggal: undefined }));
            }}
          />
        )}
      </Field>

      <MoneyField
        id={FIELD.saldoNyata}
        label="Saldo nyata"
        value={saldo}
        onChange={setSaldo}
        error={errors.saldoNyata}
        hint="Saldo yang tampil di rekening atau dompet Anda pada tanggal ini."
      />

      <PreviewPanel loading={preview.isPending} tercatat={tercatat} selisih={selisih} bulanAnggaran={preview.data?.bulanAnggaran} />

      <Field id={FIELD.catatan} label="Catatan (opsional)" error={errors.catatan}>
        {(p) => <Input {...p} maxLength={200} autoComplete="off" value={catatan} onChange={(e) => setCatatan(e.target.value)} />}
      </Field>

      <Button type="submit" className="w-full" disabled={create.isPending || preview.isPending || preview.isError}>
        <Check className="size-4" aria-hidden />
        {create.isPending ? "Menyimpan…" : "Simpan penyesuaian"}
      </Button>
    </form>
  );
}

function PreviewPanel({ loading, tercatat, selisih, bulanAnggaran }: { loading: boolean; tercatat: number | null; selisih: number | null; bulanAnggaran?: Month }) {
  if (loading) return <Skeleton className="h-24 rounded-2xl" />;
  if (tercatat === null) return null;
  const note = selisih === null ? null : selisih < 0 ? "Ada pengeluaran yang belum dicatat" : selisih > 0 ? "Ada pemasukan yang belum dicatat" : "Saldo sudah cocok";
  return (
    <div aria-live="polite" className="space-y-2 rounded-2xl border border-border bg-surface-2 p-4">
      <dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
        <dt className="text-muted">Tercatat</dt>
        <dd className="text-right font-semibold tabular-nums">{formatRupiah(tercatat)}</dd>
        <dt className="text-muted">Selisih</dt>
        <dd className={cn("text-right font-semibold tabular-nums", selisih !== null && selisih < 0 && "text-danger", selisih !== null && selisih > 0 && "text-success")}>
          {selisih === null ? "—" : `${selisih > 0 ? "+" : ""}${formatRupiah(selisih)}`}
        </dd>
      </dl>
      {note ? <p className="text-sm text-muted">{note}</p> : null}
      {bulanAnggaran ? <p className="text-xs text-muted">Masuk bulan anggaran {formatMonth(bulanAnggaran)}</p> : null}
    </div>
  );
}
