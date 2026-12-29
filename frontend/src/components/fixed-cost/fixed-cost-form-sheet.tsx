"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DueDayField } from "@/components/ui/due-day-field";
import { Field, Input } from "@/components/ui/field";
import { MoneyField } from "@/components/ui/money-field";
import { MonthPicker } from "@/components/ui/month-picker";
import { Sheet } from "@/components/ui/sheet";
import { ApiError, describeError } from "@/lib/api/errors";
import { useSaveFixedCost, type FixedCost } from "@/lib/api/fixed-costs";
import type { Month } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { parseNominal } from "@/lib/nominal-input";

const MAX = 1_000_000_000_000;

type Props = { item?: FixedCost; bulanIni: Month; bulanTerakhir: Month };

export function FixedCostFormSheet({ open, onOpenChange, ...props }: Props & { open: boolean; onOpenChange: (o: boolean) => void }) {
  return (
    <Sheet
      open={open}
      onOpenChange={onOpenChange}
      title={props.item ? `Ubah ${props.item.name}` : "Tambah biaya tetap"}
      description="Terisi otomatis di Rencana tiap bulan. Satu bulan tertentu tetap bisa diubah dari Rencana."
    >
      <FixedCostForm {...props} onDone={() => onOpenChange(false)} />
    </Sheet>
  );
}

function FixedCostForm({ item, bulanIni, bulanTerakhir, onDone }: Props & { onDone: () => void }) {
  const save = useSaveFixedCost(item?.platformId);
  const [name, setName] = useState(item?.name ?? "");
  const [text, setText] = useState("");
  const [mulai, setMulai] = useState(bulanIni);
  const [dueDay, setDueDay] = useState<number | null>(item?.tanggalJatuhTempo ?? null);
  const [errors, setErrors] = useState<{ name?: string; nominal?: string }>({});
  const [formError, setFormError] = useState<string | null>(null);

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (save.isPending) return;
    // An empty amount on an edit means "keep the plan", so renaming never overwrites months changed by hand.
    const keep = !!item && text === "";
    const nominal = parseNominal(text);
    const e: typeof errors = {};
    if (!name.trim()) e.name = "Nama wajib diisi.";
    if (!keep && (nominal === null || nominal > MAX || (!item && nominal === 0))) e.nominal = "Isi nominal yang valid.";
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length > 0) return;
    save.mutate(
      {
        name: name.trim(),
        ...(keep ? {} : { nominal: nominal as number, mulai }),
        ...(dueDay !== (item?.tanggalJatuhTempo ?? null) ? { tanggalJatuhTempo: dueDay ?? 0 } : {}),
      },
      {
        onSuccess: (saved) => {
          toast.success(`${saved.name} tersimpan`);
          onDone();
        },
        onError: (err) => {
          if (err instanceof ApiError && err.code === "PLATFORM_NAME_TAKEN") setErrors({ name: "Nama sudah dipakai platform lain, termasuk yang diarsipkan." });
          else setFormError(describeError(err));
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
      <Field label="Nama" error={errors.name}>
        {(p) => <Input {...p} maxLength={60} autoComplete="off" value={name} onChange={(e) => setName(e.target.value)} />}
      </Field>
      <MoneyField
        label={item ? "Nominal baru per bulan (opsional)" : "Nominal per bulan"}
        value={text}
        onChange={setText}
        error={errors.nominal}
        hint={item ? `Sekarang ${formatRupiah(item.nominal)}. Kosongkan kalau tidak berubah, isi 0 kalau biayanya berhenti.` : undefined}
      />
      <Field
        label={item ? "Berlaku mulai bulan" : "Mulai bulan"}
        hint={item ? "Hanya dipakai kalau nominal baru diisi. Bulan itu dan sesudahnya diganti, termasuk yang pernah diubah di Rencana. Bulan sebelumnya tetap." : undefined}
      >
        {(p) => <MonthPicker {...p} value={mulai} onValueChange={setMulai} min={bulanIni} max={bulanTerakhir} />}
      </Field>
      <DueDayField value={dueDay} onChange={setDueDay} hint="Muncul di notifikasi kalau lewat tanggal ini dan belum lunas." />
      <Button type="submit" className="w-full" disabled={save.isPending}>
        {save.isPending ? "Menyimpan…" : "Simpan"}
      </Button>
      {item ? <p className="text-xs text-muted">Salah input? Arsipkan lewat halaman Platform.</p> : null}
    </form>
  );
}
