"use client";

import { RoundCheck } from "@/components/ui/round-check";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Field } from "@/components/ui/field";
import { MoneyField } from "@/components/ui/money-field";
import { MonthPicker } from "@/components/ui/month-picker";
import { Sheet } from "@/components/ui/sheet";
import { describeError } from "@/lib/api/errors";
import { useFillSavingsPlan, useSetSavingsPlan } from "@/lib/api/plans";
import type { Month } from "@/lib/api/types";
import { formatMonth } from "@/lib/month";
import { maskNominal, parseNominal } from "@/lib/nominal-input";

export type SavingsTarget = { bulan: Month; nominal: number; fill?: boolean };

const MAX = 1_000_000_000_000;

export function SavingsPlanSheet({ target, months, onClose }: { target: SavingsTarget | null; months: Month[]; onClose: () => void }) {
  return (
    <Sheet open={target !== null} onOpenChange={(o) => !o && onClose()} title={target?.fill ? "Isi rencana tabungan" : "Ubah rencana tabungan"} description={target?.fill ? undefined : target ? `Rencana setor · ${formatMonth(target.bulan)}` : undefined}>
      {target ? <Form key={target.bulan} target={target} months={months} onDone={onClose} /> : null}
    </Sheet>
  );
}

function Form({ target, months, onDone }: { target: SavingsTarget; months: Month[]; onDone: () => void }) {
  const save = useSetSavingsPlan();
  const fill = useFillSavingsPlan();
  const [text, setText] = useState(target.nominal > 0 ? maskNominal(String(target.nominal)) : "");
  const [filling, setFilling] = useState(target.fill === true);
  const [from, setFrom] = useState(months[0]);
  const [to, setTo] = useState(months[months.length - 1]);
  const [onlyEmpty, setOnlyEmpty] = useState(false);
  const [error, setError] = useState<string | undefined>();
  const [formError, setFormError] = useState<string | null>(null);
  const pending = save.isPending || fill.isPending;

  function send(nominal: number) {
    setFormError(null);
    save.mutate(
      { bulan: target.bulan, nominal },
      {
        onSuccess: () => {
          toast.success(nominal === 0 ? "Rencana tabungan dikosongkan" : "Rencana tabungan tersimpan");
          onDone();
        },
        onError: (e) => setFormError(describeError(e)),
      },
    );
  }

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (pending) return;
    const nominal = parseNominal(text);
    if (nominal === null || nominal > MAX) {
      setError(filling ? "Isi nominal yang valid." : "Isi nominal, atau pilih Kosongkan.");
      return;
    }
    setError(undefined);
    if (!filling) return send(nominal);
    if (from > to) return setFormError("Bulan awal tidak boleh setelah bulan akhir.");
    setFormError(null);
    fill.mutate(
      { from, to, nominal, onlyEmpty },
      {
        onSuccess: (r) => {
          toast.success(`${r.updated} bulan diisi${r.skipped ? `, ${r.skipped} dilewati` : ""}`);
          onDone();
        },
        onError: (e) => setFormError(describeError(e)),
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
      <MoneyField label={filling ? "Nominal per bulan" : "Nominal setoran"} value={text} onChange={setText} error={error} />
      {filling ? (
        <>
          <div className="grid grid-cols-2 gap-4">
            <Field label="Dari bulan">{(p) => <MonthPicker {...p} value={from} onValueChange={setFrom} min={months[0]} max={months[months.length - 1]} />}</Field>
            <Field label="Sampai bulan">{(p) => <MonthPicker {...p} value={to} onValueChange={setTo} min={months[0]} max={months[months.length - 1]} />}</Field>
          </div>
          <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm">
            <RoundCheck label="Hanya isi bulan yang masih kosong" checked={onlyEmpty} onCheckedChange={setOnlyEmpty} />
            Hanya isi bulan yang masih kosong
          </label>
        </>
      ) : null}
      <div className="flex gap-3">
        {!filling && target.nominal > 0 ? (
          <Button variant="secondary" className="flex-1" disabled={pending} onClick={() => send(0)}>
            Kosongkan
          </Button>
        ) : null}
        <Button type="submit" className="flex-1" disabled={pending}>
          {pending ? "Menyimpan…" : filling ? "Isi rencana" : "Simpan"}
        </Button>
      </div>
      {target.fill ? null : (
        <Button variant="ghost" className="w-full" onClick={() => setFilling((f) => !f)}>
          {filling ? "Ubah satu bulan saja" : "Isi beberapa bulan"}
        </Button>
      )}
    </form>
  );
}
