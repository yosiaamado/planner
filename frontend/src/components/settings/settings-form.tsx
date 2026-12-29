"use client";

import { RefreshCw } from "lucide-react";
import { useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { DatePicker } from "@/components/ui/date-picker";
import { MonthPicker } from "@/components/ui/month-picker";
import { Field, Input } from "@/components/ui/field";
import { Skeleton } from "@/components/ui/skeleton";
import { ApiError, describeError } from "@/lib/api/errors";
import { useSaveSettings, useSettings, type Settings } from "@/lib/api/settings";
import { formatNominalInput, maskNominal, parseSignedNominal } from "@/lib/nominal-input";

const MAX = 1_000_000_000_000;

type Key = "saldoAwal" | "saldoAwalTabungan" | "tanggalSaldoAwal" | "bulanMulaiRencana" | "gajiDefault" | "tanggalBatasGaji" | "targetTabunganPerBulan" | "bufferMinimum";
type Errors = Partial<Record<Key, string>>;

export function SettingsForm() {
  const q = useSettings();
  return (
    <Card index={1} aria-labelledby="set-title">
      <h2 id="set-title" className="text-base font-semibold">
        Keuangan dasar
      </h2>
      <p className="mb-4 text-sm text-muted">Dasar perhitungan saldo, proyeksi, dan ruang aman.</p>
      {q.data ? (
        <Form settings={q.data} />
      ) : q.isError ? (
        <div role="alert" className="space-y-3 rounded-lg bg-danger-soft p-4 text-sm text-danger">
          <p className="font-medium">Pengaturan belum bisa dimuat. {describeError(q.error)}</p>
          <Button variant="secondary" onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </div>
      ) : (
        <div aria-busy="true" className="space-y-4">
          <Skeleton className="h-11" />
          <Skeleton className="h-11" />
          <Skeleton className="h-11" />
        </div>
      )}
    </Card>
  );
}

function Form({ settings }: { settings: Settings }) {
  const save = useSaveSettings();
  const formRef = useRef<HTMLFormElement>(null);
  const [saldoAwal, setSaldoAwal] = useState(maskNominal(String(settings.saldoAwal), true));
  const [tanggalSaldoAwal, setTanggalSaldoAwal] = useState(settings.tanggalSaldoAwal);
  const [bulanMulai, setBulanMulai] = useState(settings.bulanMulaiRencana);
  const [gaji, setGaji] = useState(formatNominalInput(settings.gajiDefault));
  const [batas, setBatas] = useState(String(settings.tanggalBatasGaji));
  const [target, setTarget] = useState(formatNominalInput(settings.targetTabunganPerBulan));
  const [buffer, setBuffer] = useState(formatNominalInput(settings.bufferMinimum));
  const [saldoTabungan, setSaldoTabungan] = useState(formatNominalInput(settings.saldoAwalTabungan));
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);

  function validate() {
    const e: Errors = {};
    const saldo = parseSignedNominal(saldoAwal);
    if (saldo === null) e.saldoAwal = "Isi saldo awal (boleh negatif).";
    if (!tanggalSaldoAwal) e.tanggalSaldoAwal = "Pilih tanggal saldo awal.";
    if (!/^\d{4}-(0[1-9]|1[0-2])$/.test(bulanMulai)) e.bulanMulaiRencana = "Pilih bulan mulai rencana.";
    const money = (raw: string, key: Key, label: string) => {
      const n = parseSignedNominal(raw);
      if (n === null) e[key] = `Isi ${label}.`;
      else if (n < 0 || n > MAX) e[key] = `${label[0].toUpperCase()}${label.slice(1)} harus antara 0 dan Rp1 triliun.`;
      return n;
    };
    const gajiN = money(gaji, "gajiDefault", "gaji default");
    const targetN = money(target, "targetTabunganPerBulan", "target tabungan");
    const bufferN = money(buffer, "bufferMinimum", "buffer minimum");
    const tabunganN = money(saldoTabungan, "saldoAwalTabungan", "saldo awal tabungan");
    const batasN = /^\d+$/.test(batas) ? Number(batas) : NaN;
    if (!(batasN >= 1 && batasN <= 28)) e.tanggalBatasGaji = "Tanggal batas gaji harus 1 sampai 28.";
    return { e, values: { saldo, gajiN, targetN, bufferN, tabunganN, batasN } };
  }

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (save.isPending) return;
    const { e, values } = validate();
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length > 0) {
      setTimeout(() => formRef.current?.querySelector<HTMLElement>("[aria-invalid='true']")?.focus(), 0);
      return;
    }
    save.mutate(
      {
        saldoAwal: values.saldo as number,
        tanggalSaldoAwal,
        bulanMulaiRencana: bulanMulai,
        gajiDefault: values.gajiN as number,
        tanggalBatasGaji: values.batasN,
        targetTabunganPerBulan: values.targetN as number,
        bufferMinimum: values.bufferN as number,
        saldoAwalTabungan: values.tabunganN as number,
      },
      {
        onSuccess: () => toast.success("Pengaturan tersimpan"),
        onError: (err) => {
          if (err instanceof ApiError && err.errors) {
            const mapped: Errors = {};
            for (const [k, v] of Object.entries(err.errors)) mapped[k as Key] = v[0];
            setErrors(mapped);
          }
          setFormError(describeError(err));
        },
      },
    );
  }

  const money = (value: string, set: (v: string) => void, neg = false) => ({
    inputMode: "numeric" as const,
    autoComplete: "off",
    value,
    onChange: (ev: React.ChangeEvent<HTMLInputElement>) => set(maskNominal(ev.target.value, neg)),
  });

  return (
    <form ref={formRef} onSubmit={onSubmit} noValidate className="space-y-4">
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Saldo awal" error={errors.saldoAwal} hint="Uang di tangan pada tanggal saldo awal.">
          {(p) => <Input {...p} {...money(saldoAwal, setSaldoAwal, true)} className="tabular-nums" />}
        </Field>
        <Field label="Tanggal saldo awal" error={errors.tanggalSaldoAwal}>
          {(p) => <DatePicker {...p} value={tanggalSaldoAwal || null} onValueChange={setTanggalSaldoAwal} />}
        </Field>
        <Field label="Bulan mulai rencana" error={errors.bulanMulaiRencana}>
          {(p) => <MonthPicker {...p} value={bulanMulai || null} onValueChange={setBulanMulai} />}
        </Field>
        <Field label="Tanggal batas gaji" error={errors.tanggalBatasGaji} hint="Bulan anggaran dimulai di tanggal ini. Contoh: kalau diisi 28, tanggal 28 Desember sudah dihitung sebagai Januari di semua halaman.">
          {(p) => <Input {...p} inputMode="numeric" autoComplete="off" value={batas} onChange={(e) => setBatas(e.target.value.replace(/\D/g, "").slice(0, 2))} />}
        </Field>
        <Field label="Gaji default" error={errors.gajiDefault}>
          {(p) => <Input {...p} {...money(gaji, setGaji)} className="tabular-nums" />}
        </Field>
        <Field label="Target tabungan per bulan" error={errors.targetTabunganPerBulan}>
          {(p) => <Input {...p} {...money(target, setTarget)} className="tabular-nums" />}
        </Field>
        <Field label="Buffer minimum" error={errors.bufferMinimum} hint="Saldo di bawah angka ini ditandai peringatan.">
          {(p) => <Input {...p} {...money(buffer, setBuffer)} className="tabular-nums" />}
        </Field>
        <Field label="Saldo awal tabungan" error={errors.saldoAwalTabungan} hint="Saldo tabungan sebelum catatan pertama.">
          {(p) => <Input {...p} {...money(saldoTabungan, setSaldoTabungan)} className="tabular-nums" />}
        </Field>
      </div>
      <p className="text-xs text-muted">
        Zona waktu {settings.timezone} · mata uang {settings.mataUang} (tidak bisa diubah).
      </p>
      <Button type="submit" disabled={save.isPending}>
        {save.isPending ? "Menyimpan…" : "Simpan pengaturan"}
      </Button>
    </form>
  );
}
