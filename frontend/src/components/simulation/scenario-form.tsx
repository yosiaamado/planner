"use client";

import { RoundCheck } from "@/components/ui/round-check";
import { ChevronDown, Search } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Field, Input } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import { describeError } from "@/lib/api/errors";
import type { Platform } from "@/lib/api/platforms";
import { useMinimalPrincipal, type LoanOption } from "@/lib/api/simulation";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { LineRows, OverrideRows } from "./adjustment-rows";
import { IntField, MoneyField, MonthField } from "./fields";
import { findThr, type BuildResult, type Draft, type LoanKind } from "./scenario-draft";

const KIND_LABEL: Record<LoanKind, string> = {
  none: "Tanpa pinjaman baru",
  institusi: "Pinjaman bank atau aplikasi",
  skala: "Perkirakan dari penawaran yang ada",
  pribadi: "Pinjaman pribadi",
};

const KIND_HINT: Record<LoanKind, string> = {
  none: "Menghitung Rencana Anda apa adanya. Cocok sebagai pembanding.",
  institusi: "Anda sudah tahu pokok, uang cair, dan cicilannya.",
  skala: "Anda punya satu penawaran dan ingin mencoba nominal lain dengan bunga yang sama.",
  pribadi: "Pinjam ke orang, dikembalikan sekaligus di satu bulan.",
};

type Props = {
  draft: Draft;
  onChange: (patch: Partial<Draft>) => void;
  loans: LoanOption[];
  platforms: Platform[];
  months: string[];
  currentMonth: string;
  bufferMinimum: number;
  build: (opts?: { pokokFallback?: number }) => BuildResult;
};

function CheckList({ legend, hint, items, selected, onToggle }: { legend: string; hint: string; items: LoanOption[]; selected: string[]; onToggle: (id: string) => void }) {
  if (items.length === 0) return null;
  return (
    <fieldset className="space-y-2">
      <legend className="text-sm font-semibold">{legend}</legend>
      <p className="text-xs text-muted">{hint}</p>
      <ul className="space-y-1">
        {items.map((l) => (
          <li key={l.id}>
            <label className="flex min-h-11 cursor-pointer items-center gap-3 rounded-lg px-1 text-sm">
              <RoundCheck label={l.nama} checked={selected.includes(l.id)} onCheckedChange={() => onToggle(l.id)} />
              <span className="min-w-0 flex-1 truncate">{l.nama}</span>
              <span className="shrink-0 tabular-nums text-muted">{formatRupiah(l.cair)}</span>
            </label>
          </li>
        ))}
      </ul>
    </fieldset>
  );
}

function MinimalSearch({ draft, onChange, bufferMinimum, build }: Pick<Props, "draft" | "onChange" | "bufferMinimum" | "build">) {
  const search = useMinimalPrincipal();
  const [error, setError] = useState<string | null>(null);
  const res = search.data;

  function run() {
    setError(null);
    if (!draft.step || draft.step < 1 || draft.step > 1_000_000_000) return setError("Kelipatan harus antara Rp1 dan Rp1.000.000.000.");
    if (!draft.maxPokok || draft.maxPokok < draft.step) return setError("Batas maksimum harus lebih besar dari kelipatan.");
    const built = build({ pokokFallback: draft.step });
    if (!built.ok) return setError(built.error);
    search.mutate({ scenario: built.input, loanIndex: 0, step: draft.step, maxPokok: draft.maxPokok });
  }

  return (
    <div className="space-y-3 rounded-xl border border-border p-4">
      <div>
        <h4 className="text-sm font-semibold">Cari nominal minimal</h4>
        <p className="text-xs text-muted">Pokok terkecil yang membuat saldo terendah tidak di bawah buffer {formatRupiah(bufferMinimum)}.</p>
      </div>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <MoneyField label="Naik per langkah" value={draft.step} onChange={(step) => onChange({ step })} />
        <MoneyField label="Batas maksimum pokok" value={draft.maxPokok} onChange={(maxPokok) => onChange({ maxPokok })} />
      </div>
      <Button variant="secondary" onClick={run} disabled={search.isPending}>
        <Search className="size-4" aria-hidden />
        {search.isPending ? "Mencari…" : "Cari nominal minimal"}
      </Button>
      <div aria-live="polite" className="space-y-2">
        {error || search.isError ? (
          <p role="alert" className="text-sm font-medium text-danger">
            {error ?? describeError(search.error)}
          </p>
        ) : null}
        {res && res.found ? (
          <div className="space-y-3 rounded-xl bg-success-soft p-4 text-success">
            <p className="text-xs font-semibold uppercase tracking-wider">Ditemukan</p>
            <p className="text-2xl font-semibold tabular-nums">{formatRupiah(res.pokok)}</p>
            <p className="text-sm">
              Cair {formatRupiah(res.cair)}, cicilan {formatRupiah(res.cicilan)} per bulan. Saldo terendah {formatRupiah(res.saldoTerendah.saldo)} ({formatMonth(res.saldoTerendah.bulan)}). Diperiksa {res.checked} nilai.
            </p>
            <Button variant="secondary" onClick={() => onChange({ pokok: res.pokok })}>
              Pakai pokok ini
            </Button>
          </div>
        ) : null}
        {res && !res.found ? (
          <p className="rounded-xl bg-warning-soft p-4 text-sm font-medium text-warning">
            Tidak ada pokok sampai {formatRupiah(draft.maxPokok ?? 0)} yang membuat saldo terendah mencapai buffer ({res.checked} nilai diperiksa). Coba naikkan batas atau ubah penyesuaian lain.
          </p>
        ) : null}
      </div>
    </div>
  );
}

export function ScenarioForm({ draft, onChange, loans, platforms, months, currentMonth, bufferMinimum, build }: Props) {
  const thr = findThr(platforms);
  const toggle = (key: "excludeLoanIds" | "includeLoanIds", id: string) =>
    onChange({ [key]: draft[key].includes(id) ? draft[key].filter((x) => x !== id) : [...draft[key], id] });
  const existing = loans.filter((l) => l.status === "aktif" || l.status === "lunas");
  const planned = loans.filter((l) => l.status === "rencana");
  const adjustments =
    draft.extraIncome.length + draft.extraExpense.length + draft.overrides.length + draft.excludeLoanIds.length + draft.includeLoanIds.length + (draft.tanpaThr ? 1 : 0);

  return (
    <div className="space-y-5">
      <Field label="Nama skenario" hint="Bebas, supaya mudah dibedakan di hasil.">{(p) => <Input {...p} value={draft.nama} maxLength={80} onChange={(e) => onChange({ nama: e.target.value })} />}</Field>

      <section className="space-y-4" aria-label="Data pinjaman baru">
        <Field label="Pinjaman baru" hint={KIND_HINT[draft.kind]}>
          {(p) => (
            <Select {...p} value={draft.kind} onValueChange={(v) => onChange({ kind: v as LoanKind })} options={(Object.keys(KIND_LABEL) as LoanKind[]).map((k) => ({ value: k, label: KIND_LABEL[k] }))} />
          )}
        </Field>

        {draft.kind === "skala" ? (
          <div className="space-y-3 rounded-xl bg-surface-2 p-4">
            <h4 className="text-sm font-semibold">Penawaran yang Anda punya</h4>
            <p className="text-xs text-muted">Salin angkanya dari penawaran itu. Uang cair dan cicilan untuk nominal lain dihitung sebanding.</p>
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
              <MoneyField label="Pokok acuan" value={draft.refPokok} onChange={(refPokok) => onChange({ refPokok })} placeholder="16.000.000" />
              <MoneyField label="Cair acuan" value={draft.refCair} onChange={(refCair) => onChange({ refCair })} placeholder="15.000.000" />
              <MoneyField label="Cicilan acuan" value={draft.refCicilan} onChange={(refCicilan) => onChange({ refCicilan })} placeholder="1.500.000" />
            </div>
          </div>
        ) : null}

        {draft.kind === "skala" || draft.kind === "institusi" ? (
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <MoneyField label={draft.kind === "skala" ? "Pokok yang dicoba" : "Pokok"} value={draft.pokok} onChange={(pokok) => onChange({ pokok })} />
            {draft.kind === "institusi" ? (
              <>
                <MoneyField label="Uang cair" value={draft.cair} onChange={(cair) => onChange({ cair })} />
                <MoneyField label="Cicilan per bulan" value={draft.cicilan} onChange={(cicilan) => onChange({ cicilan })} />
              </>
            ) : null}
            <IntField label="Tenor (bulan)" value={draft.tenor} onChange={(tenor) => onChange({ tenor })} />
            <MonthField label="Bulan cair" value={draft.bulanCair} onChange={(bulanCair) => onChange({ bulanCair })} options={months} />
            <MonthField label="Cicilan pertama" value={draft.bulanCicilanPertama} onChange={(bulanCicilanPertama) => onChange({ bulanCicilanPertama })} options={months} />
          </div>
        ) : null}

        {draft.kind === "pribadi" ? (
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <MoneyField label="Jumlah diterima" value={draft.cair} onChange={(cair) => onChange({ cair })} />
            <MoneyField label="Total dikembalikan" value={draft.totalKembali} onChange={(totalKembali) => onChange({ totalKembali })} />
            <MonthField label="Bulan cair" value={draft.bulanCair} onChange={(bulanCair) => onChange({ bulanCair })} options={months} />
            <MonthField label="Bulan kembali" value={draft.bulanKembali} onChange={(bulanKembali) => onChange({ bulanKembali })} options={months} />
          </div>
        ) : null}

        {draft.kind === "skala" ? <MinimalSearch draft={draft} onChange={onChange} bufferMinimum={bufferMinimum} build={build} /> : null}
      </section>

      <details className="group rounded-xl border border-border">
        <summary className="flex min-h-12 cursor-pointer list-none items-center justify-between gap-3 px-4 text-sm font-semibold [&::-webkit-details-marker]:hidden">
          <span className="min-w-0 py-2">
            Penyesuaian lain
            <span className="block text-xs font-normal text-muted">THR, pinjaman lain, atau pemasukan dan pengeluaran sekali.</span>
          </span>
          <span className="flex shrink-0 items-center gap-2 text-xs font-medium text-muted">
            {adjustments > 0 ? `${adjustments} aktif` : "Opsional"}
            <ChevronDown className="size-4 text-muted transition-transform duration-150 group-open:rotate-180 motion-reduce:transition-none" aria-hidden />
          </span>
        </summary>
        <div className="space-y-6 border-t border-border p-4">
          <label className="flex min-h-11 items-start gap-3 text-sm">
            <RoundCheck label="Tanpa THR" checked={draft.tanpaThr} disabled={!thr} onCheckedChange={(v) => onChange({ tanpaThr: v })} />
            <span>
              <span className="block font-medium">Tanpa THR</span>
              <span className="block text-xs text-muted">{thr ? `Abaikan pemasukan ${thr.name} untuk menguji risiko.` : "Belum ada platform pemasukan tambahan bernama THR."}</span>
            </span>
          </label>
          <CheckList legend="Sertakan pinjaman berstatus rencana" hint="Dihitung seolah-olah sudah aktif." items={planned} selected={draft.includeLoanIds} onToggle={(id) => toggle("includeLoanIds", id)} />
          <CheckList legend="Keluarkan pinjaman yang sudah ada" hint="Berguna untuk membandingkan penawaran baru dengan pinjaman berjalan." items={existing} selected={draft.excludeLoanIds} onToggle={(id) => toggle("excludeLoanIds", id)} />
          <LineRows
            title="Pemasukan sekali"
            hint="Misalnya THR 7/12 gaji di bulan tertentu."
            addLabel="Tambah pemasukan"
            rows={draft.extraIncome}
            onChange={(extraIncome) => onChange({ extraIncome })}
            months={months}
            defaultMonth={currentMonth}
          />
          <LineRows
            title="Pengeluaran sekali"
            hint="Pengeluaran di luar rencana, hanya pada bulan itu."
            addLabel="Tambah pengeluaran"
            rows={draft.extraExpense}
            onChange={(extraExpense) => onChange({ extraExpense })}
            months={months}
            defaultMonth={currentMonth}
          />
          <OverrideRows rows={draft.overrides} onChange={(overrides) => onChange({ overrides })} platforms={platforms} months={months} defaultMonth={currentMonth} />
        </div>
      </details>
    </div>
  );
}
