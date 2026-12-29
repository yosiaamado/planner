"use client";

import { Check } from "lucide-react";
import { useMemo, useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Combobox } from "@/components/ui/combobox";
import { DueDayField } from "@/components/ui/due-day-field";
import { Field, Input } from "@/components/ui/field";
import { MoneyField } from "@/components/ui/money-field";
import { MonthPicker } from "@/components/ui/month-picker";
import { Select } from "@/components/ui/select";
import { Sheet } from "@/components/ui/sheet";
import { ApiError, describeError } from "@/lib/api/errors";
import { LOAN_TIPE_LABEL, useSaveLoan, type Loan, type LoanInput } from "@/lib/api/loans";
import { usePlatforms } from "@/lib/api/platforms";
import type { LoanTipe, Month } from "@/lib/api/types";
import { addMonths } from "@/lib/month";
import { maskNominal, parseNominal } from "@/lib/nominal-input";
import { useCurrentMonth } from "@/lib/use-current-month";
import { cn } from "@/lib/utils";
import { JadwalEditor, jadwalTotal, type JadwalRow } from "./jadwal-editor";
import { LoanMetrics } from "./loan-metrics";

const MAX = 1_000_000_000_000;
type ErrKey = "nama" | "bulanCair" | "platformCairId" | "platformCicilanId" | "pokok" | "cair" | "cicilan" | "tenorBulan" | "bulanCicilanPertama" | "totalKembali" | "jadwalKembali";
type Errors = Partial<Record<ErrKey, string>>;

export function LoanFormSheet({ open, onOpenChange, loan, onSaved }: { open: boolean; onOpenChange: (o: boolean) => void; loan?: Loan; onSaved?: (l: Loan) => void }) {
  const { month } = useCurrentMonth();
  return (
    <Sheet open={open} onOpenChange={onOpenChange} title={loan ? "Ubah pinjaman" : "Tambah pinjaman"} description="Cicilan dan pencairan otomatis masuk ke Rencana saat pinjaman aktif.">
      <LoanForm key={month} currentMonth={month} loan={loan} onSaved={onSaved} onClose={() => onOpenChange(false)} />
    </Sheet>
  );
}

function monthList(start: string, count: number, include: string[]): string[] {
  const list = new Set(Array.from({ length: count }, (_, i) => addMonths(start, i)));
  for (const m of include) if (m) list.add(m);
  return [...list].sort();
}

function LoanForm({ currentMonth, loan, onSaved, onClose }: { currentMonth: Month; loan?: Loan; onSaved?: (l: Loan) => void; onClose: () => void }) {
  const edit = Boolean(loan);
  const save = useSaveLoan(loan?.id);
  const platforms = usePlatforms(false);
  const keySeq = useRef(0);
  const nextKey = () => `r${keySeq.current++}`;

  const [tipe, setTipe] = useState<LoanTipe>(loan?.tipe ?? "institusi");
  const [nama, setNama] = useState(loan?.nama ?? "");
  const [status, setStatus] = useState<"rencana" | "aktif">("rencana");
  const [bulanCair, setBulanCair] = useState(loan?.bulanCair ?? currentMonth);
  const [cairId, setCairId] = useState(loan?.platformCairId ?? "");
  const [cicilanId, setCicilanId] = useState(loan?.platformCicilanId ?? "");
  const [pickedDue, setPickedDue] = useState<{ day: number | null } | null>(null);
  const [catatan, setCatatan] = useState(loan?.catatan ?? "");
  const [pokok, setPokok] = useState(loan?.pokok ? maskNominal(String(loan.pokok)) : "");
  const [cair, setCair] = useState(loan ? maskNominal(String(loan.cair)) : "");
  const [cicilan, setCicilan] = useState(loan?.cicilan ? maskNominal(String(loan.cicilan)) : "");
  const [tenor, setTenor] = useState(loan?.tenorBulan ? String(loan.tenorBulan) : "12");
  const [pertama, setPertama] = useState(loan?.bulanCicilanPertama ?? addMonths(loan?.bulanCair ?? currentMonth, 1));
  const [totalKembali, setTotalKembali] = useState(loan?.totalKembali ? maskNominal(String(loan.totalKembali)) : "");
  const [rows, setRows] = useState<JadwalRow[]>(() =>
    loan?.jadwalKembali?.length
      ? loan.jadwalKembali.map((r, i) => ({ key: `i${i}`, bulan: r.bulan, nominal: maskNominal(String(r.nominal)) }))
      : [{ key: "i0", bulan: addMonths(loan?.bulanCair ?? currentMonth, 1), nominal: "" }],
  );
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saved, setSaved] = useState<Loan | null>(null);

  const base = currentMonth;
  const months = useMemo(() => monthList(addMonths(base, -12), 96, [bulanCair, pertama, ...rows.map((r) => r.bulan)]), [base, bulanCair, pertama, rows]);
  const cairPlatforms = (platforms.data ?? []).filter((p) => p.jenis === "pemasukan_tambahan");
  const cicilanPlatforms = (platforms.data ?? []).filter((p) => p.jenis === "cicilan_utang");
  const cicilanPlatform = cicilanPlatforms.find((p) => p.id === cicilanId);
  const dueDay = pickedDue ? pickedDue.day : (cicilanPlatform?.tanggalJatuhTempo ?? null);

  function validate(): Errors {
    const e: Errors = {};
    const n = nama.trim();
    if (!n) e.nama = "Nama wajib diisi.";
    else if (n.length > 80) e.nama = "Nama maksimal 80 karakter.";
    if (!cairId) e.platformCairId = "Pilih platform pencairan.";
    if (!cicilanId) e.platformCicilanId = "Pilih platform cicilan.";
    const cairN = parseNominal(cair);
    if (!cairN || cairN <= 0) e.cair = "Isi dana cair lebih dari 0.";
    else if (cairN > MAX) e.cair = "Nominal terlalu besar.";
    if (tipe === "institusi") {
      const pokokN = parseNominal(pokok);
      const cicilanN = parseNominal(cicilan);
      const tenorN = /^\d+$/.test(tenor) ? Number(tenor) : NaN;
      if (!pokokN || pokokN <= 0) e.pokok = "Isi pokok lebih dari 0.";
      else if (cairN && cairN > pokokN) e.cair = "Dana cair tidak boleh lebih besar dari pokok.";
      if (!cicilanN || cicilanN <= 0) e.cicilan = "Isi cicilan per bulan lebih dari 0.";
      if (!(tenorN >= 1 && tenorN <= 120)) e.tenorBulan = "Tenor harus 1 sampai 120 bulan.";
      if (pertama < bulanCair) e.bulanCicilanPertama = "Cicilan pertama tidak boleh sebelum bulan cair.";
    } else {
      const totalN = parseNominal(totalKembali);
      if (!totalN || totalN <= 0) e.totalKembali = "Isi total yang harus dikembalikan.";
      else if (cairN && totalN < cairN) e.totalKembali = "Total kembali tidak boleh kurang dari dana cair.";
      const nominals = rows.map((r) => parseNominal(r.nominal));
      if (nominals.some((x) => !x)) e.jadwalKembali = "Isi nominal setiap pembayaran (lebih dari 0).";
      else if (new Set(rows.map((r) => r.bulan)).size !== rows.length) e.jadwalKembali = "Bulan pembayaran tidak boleh kembar.";
      else if (rows.some((r) => r.bulan < bulanCair)) e.jadwalKembali = "Pembayaran tidak boleh sebelum bulan cair.";
      else if (totalN && jadwalTotal(rows) !== totalN) e.jadwalKembali = "Total jadwal harus sama dengan total kembali.";
    }
    return e;
  }

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (save.isPending) return;
    const e = validate();
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length > 0) {
      setTimeout(() => document.querySelector<HTMLElement>("#loan-form [aria-invalid='true']")?.focus(), 0);
      return;
    }
    const common = {
      nama: nama.trim(),
      cair: parseNominal(cair) as number,
      bulanCair,
      platformCairId: cairId,
      platformCicilanId: cicilanId,
      ...(pickedDue ? { tanggalJatuhTempo: pickedDue.day ?? 0 } : {}),
      ...(catatan.trim() ? { catatan: catatan.trim() } : edit ? { catatan: null } : {}),
      ...(edit ? {} : { status }),
    };
    const body: LoanInput =
      tipe === "institusi"
        ? { ...common, tipe, pokok: parseNominal(pokok) as number, cicilan: parseNominal(cicilan) as number, tenorBulan: Number(tenor), bulanCicilanPertama: pertama }
        : { ...common, tipe, totalKembali: parseNominal(totalKembali) as number, jadwalKembali: rows.map((r) => ({ bulan: r.bulan, nominal: parseNominal(r.nominal) as number })) };
    save.mutate(body, {
      onSuccess: (res) => {
        toast.success(`${res.nama} tersimpan`);
        setSaved(res);
        onSaved?.(res);
      },
      onError: (err) => {
        const mapped: Errors = {};
        if (err instanceof ApiError) {
          if (err.code === "PLATFORM_JENIS_MISMATCH") mapped.platformCairId = "Jenis platform tidak sesuai. Pencairan memakai pemasukan tambahan, cicilan memakai cicilan utang.";
          else if (err.code === "PLATFORM_ARCHIVED") mapped.platformCairId = "Salah satu platform sudah diarsipkan. Pilih platform aktif.";
          else if (err.errors) {
            for (const [k, v] of Object.entries(err.errors)) {
              const key = k.split(/[.[]/)[0] as ErrKey;
              mapped[key] = v[0];
            }
          }
        }
        setErrors(mapped);
        if (Object.keys(mapped).length === 0) setFormError(describeError(err));
      },
    });
  }

  if (saved) {
    return (
      <div className="space-y-4">
        <p className="text-sm text-muted">{saved.nama} sudah tersimpan. Ini perhitungan biayanya:</p>
        <LoanMetrics loan={saved} />
        <Button className="w-full" onClick={onClose}>
          Selesai
        </Button>
      </div>
    );
  }

  const totalN = parseNominal(totalKembali);

  return (
    <form id="loan-form" onSubmit={onSubmit} noValidate className="space-y-4">
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}

      <fieldset disabled={edit} className="space-y-1.5">
        <legend className="text-sm font-medium">Jenis pinjaman</legend>
        <div className="grid grid-cols-2 gap-2">
          {(["institusi", "pribadi"] as const).map((t) => (
            <label key={t} className={cn("flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-lg border px-3 text-sm font-medium", tipe === t ? "border-accent bg-accent-soft text-accent-text" : "border-border bg-surface", edit && "cursor-not-allowed opacity-70")}>
              <input type="radio" name="tipe" value={t} className="sr-only" checked={tipe === t} onChange={() => setTipe(t)} />
              {LOAN_TIPE_LABEL[t]}
            </label>
          ))}
        </div>
        {edit ? <p className="text-xs text-muted">Jenis pinjaman tidak bisa diubah setelah dibuat.</p> : null}
      </fieldset>

      <Field label="Nama pinjaman" error={errors.nama}>
        {(p) => <Input {...p} maxLength={80} autoComplete="off" value={nama} onChange={(e) => setNama(e.target.value)} />}
      </Field>

      {!edit ? (
        <Field label="Status awal" hint="Rencana belum masuk ke Rencana bulanan. Aktif langsung membuat cicilannya.">
          {(p) => (
            <Select
              {...p}
              value={status}
              onValueChange={(v) => setStatus(v as "rencana" | "aktif")}
              options={[
                { value: "rencana", label: "Rencana" },
                { value: "aktif", label: "Aktif" },
              ]}
            />
          )}
        </Field>
      ) : null}

      {tipe === "institusi" ? <MoneyField label="Pokok pinjaman" value={pokok} onChange={setPokok} error={errors.pokok} /> : null}
      <MoneyField label="Dana cair" value={cair} onChange={setCair} error={errors.cair} hint={tipe === "institusi" ? "Setelah potongan awal." : undefined} />

      <Field label="Bulan cair" error={errors.bulanCair}>
        {(p) => (
          <MonthPicker {...p} value={bulanCair} onValueChange={setBulanCair} min={months[0]} max={months[months.length - 1]} />
        )}
      </Field>

      {tipe === "institusi" ? (
        <>
          <MoneyField label="Cicilan per bulan" value={cicilan} onChange={setCicilan} error={errors.cicilan} />
          <div className="grid grid-cols-2 gap-4">
            <Field label="Tenor (bulan)" error={errors.tenorBulan}>
              {(p) => <Input {...p} inputMode="numeric" autoComplete="off" value={tenor} onChange={(e) => setTenor(e.target.value.replace(/\D/g, "").slice(0, 3))} />}
            </Field>
            <Field label="Cicilan pertama" error={errors.bulanCicilanPertama}>
              {(p) => (
                <MonthPicker {...p} value={pertama} onValueChange={setPertama} min={months[0]} max={months[months.length - 1]} />
              )}
            </Field>
          </div>
        </>
      ) : (
        <>
          <MoneyField label="Total harus dikembalikan" value={totalKembali} onChange={setTotalKembali} error={errors.totalKembali} />
          <JadwalEditor rows={rows} onChange={setRows} months={months} expectedTotal={totalN} error={errors.jadwalKembali} nextKey={nextKey} nextMonth={() => addMonths(rows.map((r) => r.bulan).sort().at(-1) ?? bulanCair, 1)} />
        </>
      )}

      <Field label="Platform pencairan" error={errors.platformCairId} hint="Pemasukan tambahan yang menerima dana cair.">
        {(p) => (
          <Combobox {...p} value={cairId || null} onValueChange={setCairId} placeholder="Pilih platform…" title="Pilih platform" options={cairPlatforms.map((pl) => ({ value: pl.id, label: pl.name }))} />
        )}
      </Field>
      <Field label="Platform cicilan" error={errors.platformCicilanId} hint="Cicilan utang tempat angsuran dicatat.">
        {(p) => (
          <Combobox {...p} value={cicilanId || null} onValueChange={setCicilanId} placeholder="Pilih platform…" title="Pilih platform" options={cicilanPlatforms.map((pl) => ({ value: pl.id, label: pl.name }))} />
        )}
      </Field>

      <DueDayField
        value={dueDay}
        onChange={(day) => setPickedDue({ day })}
        hint={`Muncul di notifikasi kalau lewat tanggal ini dan belum lunas. Berlaku untuk semua tagihan ${cicilanPlatform ? cicilanPlatform.name : "di platform cicilan ini"}.`}
      />

      <Field label="Catatan (opsional)">
        {(p) => <Input {...p} autoComplete="off" value={catatan} onChange={(e) => setCatatan(e.target.value)} />}
      </Field>

      <Button type="submit" className="w-full" disabled={save.isPending || platforms.isPending}>
        <Check className="size-4" aria-hidden />
        {save.isPending ? "Menyimpan…" : "Simpan"}
      </Button>
    </form>
  );
}
