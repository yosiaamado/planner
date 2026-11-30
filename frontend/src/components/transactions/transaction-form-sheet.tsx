"use client";

import { Check } from "lucide-react";
import { useMemo, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Field, Input, Select } from "@/components/ui/field";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { ApiError, describeError } from "@/lib/api/errors";
import { usePlatforms, type Platform } from "@/lib/api/platforms";
import { useSettings, type Settings } from "@/lib/api/settings";
import { useSaveTransaction, type Transaction, type TransactionResult } from "@/lib/api/transactions";
import { JENIS_LABEL, JENIS_ORDER, type DateStr, type Month } from "@/lib/api/types";
import { defaultBudgetMonth } from "@/lib/budget-month";
import { formatMonth, formatRupiah } from "@/lib/format";
import { addMonths, monthOf, todayJakarta } from "@/lib/month";
import { formatNominalInput, parseNominal } from "@/lib/nominal-input";
import { cn } from "@/lib/utils";

const MAX_NOMINAL = 1_000_000_000_000;

export type TransactionFormInitial = Partial<{ platformId: string; nominal: number; tanggal: DateStr; bulanAnggaran: Month; keterangan: string }>;

export type TransactionFormSheetProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  initial?: TransactionFormInitial;
  transaction?: Transaction;
  onSaved?: (r: TransactionResult) => void;
};

type Errors = Partial<Record<"platformId" | "nominal" | "tanggal" | "bulanAnggaran" | "keterangan", string>>;
const FIELD_IDS: Record<keyof Errors, string> = {
  platformId: "trx-platform",
  nominal: "trx-nominal",
  tanggal: "trx-tanggal",
  bulanAnggaran: "trx-bulan",
  keterangan: "trx-keterangan",
};

export function TransactionFormSheet({ open, onOpenChange, initial, transaction, onSaved }: TransactionFormSheetProps) {
  const platforms = usePlatforms(false);
  const settings = useSettings();
  const edit = Boolean(transaction);

  return (
    <Sheet open={open} onOpenChange={onOpenChange} title={edit ? "Ubah transaksi" : "Catat transaksi"} description="Pemasukan, tagihan, atau cicilan yang baru terjadi.">
      {platforms.data && settings.data ? (
        <FormBody
          platforms={platforms.data}
          settings={settings.data}
          initial={initial}
          transaction={transaction}
          onDone={(r) => {
            onSaved?.(r);
            onOpenChange(false);
          }}
        />
      ) : platforms.isError || settings.isError ? (
        <div role="alert" className="space-y-3 rounded-lg bg-danger-soft p-4 text-sm text-danger">
          <p className="font-medium">Daftar platform belum bisa dimuat. {describeError(platforms.error ?? settings.error)}</p>
          <Button variant="secondary" onClick={() => { void platforms.refetch(); void settings.refetch(); }}>
            Coba lagi
          </Button>
        </div>
      ) : (
        <div className="space-y-4" aria-busy="true">
          <Skeleton className="h-11" />
          <Skeleton className="h-11" />
          <Skeleton className="h-11" />
        </div>
      )}
    </Sheet>
  );
}

function FormBody({
  platforms,
  settings,
  initial,
  transaction,
  onDone,
}: {
  platforms: Platform[];
  settings: Settings;
  initial?: TransactionFormInitial;
  transaction?: Transaction;
  onDone: (r: TransactionResult) => void;
}) {
  const save = useSaveTransaction(transaction?.id);
  const [platformId, setPlatformId] = useState(transaction?.platformId ?? initial?.platformId ?? "");
  const [nominal, setNominal] = useState<number | null>(transaction?.nominal ?? initial?.nominal ?? null);
  const [tanggal, setTanggal] = useState<DateStr>(transaction?.tanggal ?? initial?.tanggal ?? todayJakarta());
  const [bulanOverride, setBulanOverride] = useState<Month | null>(transaction?.bulanAnggaran ?? initial?.bulanAnggaran ?? null);
  const [keterangan, setKeterangan] = useState(transaction?.keterangan ?? initial?.keterangan ?? "");
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);

  const platform = platforms.find((p) => p.id === platformId);
  const bulan = bulanOverride ?? (platform ? defaultBudgetMonth(tanggal, platform.jenis, settings.tanggalBatasGaji) : monthOf(tanggal));
  const autoBulan = platform ? defaultBudgetMonth(tanggal, platform.jenis, settings.tanggalBatasGaji) : null;

  const recent = useMemo(
    () => [...platforms].filter((p) => p.recentUseCount > 0).sort((a, b) => b.recentUseCount - a.recentUseCount).slice(0, 5),
    [platforms],
  );
  const groups = JENIS_ORDER.map((jenis) => ({ jenis, items: platforms.filter((p) => p.jenis === jenis) })).filter((g) => g.items.length > 0);
  const missingPlatform = transaction && !platforms.some((p) => p.id === transaction.platformId) ? transaction : null;

  const monthOptions = useMemo(() => {
    const base = monthOf(todayJakarta());
    const list = Array.from({ length: 19 }, (_, i) => addMonths(base, i - 6));
    if (!list.includes(bulan)) list.push(bulan);
    return list.sort();
  }, [bulan]);

  function validate(): Errors {
    const e: Errors = {};
    if (!platformId) e.platformId = "Pilih platform.";
    if (nominal === null) e.nominal = "Isi nominal.";
    else if (nominal <= 0) e.nominal = "Nominal harus lebih dari 0.";
    else if (nominal > MAX_NOMINAL) e.nominal = "Nominal terlalu besar.";
    if (!tanggal) e.tanggal = "Pilih tanggal.";
    return e;
  }

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (save.isPending) return;
    const e = validate();
    setErrors(e);
    setFormError(null);
    const first = (Object.keys(FIELD_IDS) as (keyof Errors)[]).find((k) => e[k]);
    if (first) {
      document.getElementById(FIELD_IDS[first])?.focus();
      return;
    }
    const note = keterangan.trim();
    save.mutate(
      {
        tanggal,
        platformId,
        nominal: nominal as number,
        bulanAnggaran: bulan,
        ...(note ? { keterangan: note } : transaction ? { keterangan: null } : {}),
      },
      {
        onSuccess: (res) => {
          const bill = res.bill;
          toast.success(`${res.transaction.platformName} ${formatRupiah(res.transaction.nominal)} tersimpan`, {
            description: bill ? (bill.sisa > 0 ? `Sisa tagihan ${formatRupiah(bill.sisa)}` : `Tagihan ${bill.platformName} ${formatMonth(bill.bulan)} lunas`) : undefined,
          });
          onDone(res);
        },
        onError: (err) => {
          if (err instanceof ApiError && err.errors) {
            const mapped: Errors = {};
            for (const k of Object.keys(FIELD_IDS) as (keyof Errors)[]) if (err.errors[k]?.[0]) mapped[k] = err.errors[k][0];
            setErrors(mapped);
          }
          const message = describeError(err);
          setFormError(message);
          toast.error(message);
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

      {recent.length > 0 ? (
        <div>
          <p className="mb-2 text-xs font-medium uppercase tracking-wider text-muted">Sering dipakai</p>
          <div className="-mx-1 flex gap-2 overflow-x-auto px-1 pb-1">
            {recent.map((p) => (
              <button
                key={p.id}
                type="button"
                aria-pressed={platformId === p.id}
                onClick={() => setPlatformId(p.id)}
                className={cn(
                  "min-h-11 shrink-0 rounded-full border px-4 text-sm font-medium transition-colors",
                  platformId === p.id ? "border-accent bg-accent-soft text-accent-text" : "border-border bg-surface text-text hover:bg-surface-2",
                )}
              >
                {p.name}
              </button>
            ))}
          </div>
        </div>
      ) : null}

      <Field id={FIELD_IDS.platformId} label="Platform" error={errors.platformId}>
        {(p) => (
          <Select {...p} value={platformId} onChange={(e) => setPlatformId(e.target.value)}>
            <option value="">Pilih platform…</option>
            {missingPlatform ? <option value={missingPlatform.platformId}>{missingPlatform.platformName} (diarsipkan)</option> : null}
            {groups.map((g) => (
              <optgroup key={g.jenis} label={JENIS_LABEL[g.jenis]}>
                {g.items.map((pl) => (
                  <option key={pl.id} value={pl.id}>
                    {pl.name}
                  </option>
                ))}
              </optgroup>
            ))}
          </Select>
        )}
      </Field>

      <Field id={FIELD_IDS.nominal} label="Nominal" error={errors.nominal}>
        {(p) => (
          <div className="relative">
            <span aria-hidden className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-sm font-medium text-muted">
              Rp
            </span>
            <Input
              {...p}
              id={FIELD_IDS.nominal}
              inputMode="numeric"
              autoComplete="off"
              placeholder="0"
              className="pl-10 text-lg font-semibold tabular-nums sm:text-lg"
              value={formatNominalInput(nominal)}
              onChange={(e) => setNominal(parseNominal(e.target.value))}
            />
          </div>
        )}
      </Field>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Field id={FIELD_IDS.tanggal} label="Tanggal" error={errors.tanggal}>
          {(p) => <Input {...p} type="date" value={tanggal} onChange={(e) => setTanggal(e.target.value)} />}
        </Field>
        <Field
          id={FIELD_IDS.bulanAnggaran}
          label="Bulan anggaran"
          error={errors.bulanAnggaran}
          hint={autoBulan && bulanOverride === null && autoBulan !== monthOf(tanggal) ? "Otomatis: gaji setelah batas tanggal masuk bulan berikutnya." : undefined}
        >
          {(p) => (
            <Select {...p} value={bulan} onChange={(e) => setBulanOverride(e.target.value)}>
              {monthOptions.map((m) => (
                <option key={m} value={m}>
                  {formatMonth(m)}
                </option>
              ))}
            </Select>
          )}
        </Field>
      </div>

      <Field id={FIELD_IDS.keterangan} label="Keterangan (opsional)" error={errors.keterangan}>
        {(p) => <Input {...p} maxLength={200} autoComplete="off" value={keterangan} onChange={(e) => setKeterangan(e.target.value)} />}
      </Field>

      <Button type="submit" className="w-full" disabled={save.isPending}>
        <Check className="size-4" aria-hidden />
        {save.isPending ? "Menyimpan…" : "Simpan"}
      </Button>
    </form>
  );
}
