"use client";

import { Lightbulb } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { RoundCheck } from "@/components/ui/round-check";
import { describeError } from "@/lib/api/errors";
import { usePlanGrid } from "@/lib/api/plans";
import { useMinimalPrincipal, useRunSimulation, type ScenarioInput, type ScenarioResult } from "@/lib/api/simulation";
import type { Month } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { ADVICE_MAX, ADVICE_MONTHS, ADVICE_STEP, DEFAULT_BUFFER, extraIncomeRisk, futureIncome, safeSlip, slipLines, withoutIncome, type FutureIncome } from "@/lib/loan-advice";
import { addMonths, formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";
import { IntField, MoneyField, MonthField } from "./fields";
import type { Draft } from "./scenario-draft";

export type AdvisedLoan = { pokok: number; cair: number; cicilan: number; tenor: number; bulanCair: Month; bulanCicilanPertama: Month };
export type AdviceAdjustments = Pick<ScenarioInput, "extraExpense" | "overrides">;

type Advice = {
  buffer: number;
  slip: number;
  /** Extra income left out of the calculation. */
  skipped: string[];
  adjustments: AdviceAdjustments;
  without: ScenarioResult;
  /** `null` when no single loan on these terms keeps every month above the buffer. */
  best: { loan: AdvisedLoan | null; result: ScenarioResult } | null;
};

const scenario = (nama: string, adjustments: AdviceAdjustments, loans: ScenarioInput["loans"]): ScenarioInput => ({
  nama,
  excludeLoanIds: [],
  includeLoanIds: [],
  excludePlatformIds: [],
  extraIncome: [],
  ...adjustments,
  loans,
});

type Props = { currentMonth: Month; months: Month[]; settingsBuffer?: number; example: Draft; canUse: boolean; onUse: (loan: AdvisedLoan, adjustments: AdviceAdjustments) => void };

export function LoanAdviceCard({ currentMonth, months, settingsBuffer, example, canUse, onUse }: Props) {
  const search = useMinimalPrincipal();
  const run = useRunSimulation();
  const [typedBuffer, setTypedBuffer] = useState<{ value: number | null } | null>(null);
  const grid = usePlanGrid(months[0], months[months.length - 1]);
  const incomes = grid.data ? futureIncome(grid.data) : [];
  const [skipped, setSkipped] = useState<string[]>([]);
  const [slip, setSlip] = useState<number | null>(null);
  const [pokok, setPokok] = useState<number | null>(null);
  const [cair, setCair] = useState<number | null>(null);
  const [cicilan, setCicilan] = useState<number | null>(null);
  const [tenor, setTenor] = useState<number | null>(12);
  const [bulanCair, setBulanCair] = useState(currentMonth);
  const [pertama, setPertama] = useState(addMonths(currentMonth, 1));
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [advice, setAdvice] = useState<Advice | null>(null);

  const buffer = typedBuffer ? typedBuffer.value : Math.max(DEFAULT_BUFFER, settingsBuffer ?? 0);
  const canCopy = example.kind === "institusi" && !!example.pokok && !!example.cair && !!example.cicilan && !!example.tenor;

  // Old figures under changed inputs would read as the answer to them.
  function edit<T>(set: (v: T) => void) {
    return (v: T) => {
      set(v);
      setAdvice(null);
      setError(null);
    };
  }

  function copyExample() {
    setPokok(example.pokok);
    setCair(example.cair);
    setCicilan(example.cicilan);
    setTenor(example.tenor);
    setBulanCair(example.bulanCair);
    setPertama(example.bulanCicilanPertama);
    setAdvice(null);
    setError(null);
  }

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    setAdvice(null);
    if (!pokok || !cair || !cicilan) return setError("Isi pokok, uang cair, dan cicilan dari satu contoh penawaran.");
    if (cair > pokok) return setError("Uang cair tidak boleh lebih besar dari pokok.");
    if (!tenor || tenor < 1 || tenor > 120) return setError("Tenor harus antara 1 dan 120 bulan.");
    if (pertama < bulanCair) return setError("Cicilan pertama tidak boleh sebelum bulan cair.");
    setError(null);
    setPending(true);
    try {
      const perMonth = slip ?? 0;
      const floor = buffer ?? 0;
      const timing = { tenorBulan: tenor, bulanCair, bulanCicilanPertama: pertama };
      const base = (await run.mutateAsync([scenario("Tanpa pinjaman", { extraExpense: [], overrides: [] }, [])])).results[0];
      const left = incomes.filter((s) => skipped.includes(s.platformId));
      const adjustments = { extraExpense: slipLines(base.months.slice(0, ADVICE_MONTHS).map((m) => m.bulan), perMonth), overrides: withoutIncome(left) };
      const found = await search.mutateAsync({
        scenario: scenario("Saran", adjustments, [{ tipe: "institusi", nama: "Saran", pokok: ADVICE_STEP, scale: { refPokok: pokok, refCair: cair, refCicilan: cicilan }, ...timing }]),
        loanIndex: 0,
        step: ADVICE_STEP,
        maxPokok: ADVICE_MAX,
        buffer: floor,
      });
      const loan = found.found && found.pokok > 0 ? { pokok: found.pokok, cair: found.cair, cicilan: found.cicilan } : null;
      const { results } = await run.mutateAsync([
        scenario("Tanpa pinjaman", adjustments, []),
        ...(loan ? [scenario("Saran", adjustments, [{ tipe: "institusi" as const, nama: "Saran", ...loan, ...timing }])] : []),
      ]);
      setAdvice({
        buffer: floor,
        slip: perMonth,
        skipped: left.map((s) => s.name),
        adjustments,
        without: results[0],
        best: !found.found ? null : loan ? { loan: { ...loan, tenor, bulanCair, bulanCicilanPertama: pertama }, result: results[1] } : { loan: null, result: results[0] },
      });
    } catch (err) {
      setError(describeError(err));
    } finally {
      setPending(false);
    }
  }

  return (
    <Card aria-labelledby="saran-title">
      <CardHeader
        title="Saran pinjaman"
        titleId="saran-title"
        description="Mencari pinjaman terkecil supaya bulan-bulan berikutnya cukup tanpa utang lagi. Hitungannya dari Rencana Anda, tidak termasuk isian skenario di atas."
      />
      <form onSubmit={submit} className="space-y-5" noValidate>
        <div className="grid gap-4 md:grid-cols-2">
          <MoneyField label="Buffer yang disisakan" value={buffer} onChange={edit((value: number | null) => setTypedBuffer({ value }))} hint="Saldo yang selalu tersisa, tidak bertambah tiap bulan. Tidak mengubah buffer di Pengaturan." />
          <MoneyField label="Perkiraan kelepasan per bulan" value={slip} onChange={edit(setSlip)} hint={`Uang yang dianggap habis tiap bulan untuk belanja di luar rencana, selama ${ADVICE_MONTHS} bulan. Boleh dikosongkan.`} />
        </div>
        <IncomeChecks
          incomes={incomes}
          failed={grid.isError}
          skipped={skipped}
          onToggle={(id) => edit(setSkipped)(skipped.includes(id) ? skipped.filter((x) => x !== id) : [...skipped, id])}
        />
        <section aria-labelledby="saran-contoh" className="space-y-3 border-t border-border pt-5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h3 id="saran-contoh" className="text-sm font-semibold">
                Contoh penawaran
              </h3>
              <p className="text-xs text-muted">Dipakai untuk memperkirakan potongan dan cicilan di nominal lain.</p>
            </div>
            {canCopy ? (
              <Button variant="secondary" onClick={copyExample}>
                Salin dari {example.nama.trim() || "skenario"}
              </Button>
            ) : null}
          </div>
          <div className="grid gap-4 md:grid-cols-3">
            <MoneyField label="Pokok contoh" value={pokok} onChange={edit(setPokok)} />
            <MoneyField label="Uang cair contoh" value={cair} onChange={edit(setCair)} />
            <MoneyField label="Cicilan contoh per bulan" value={cicilan} onChange={edit(setCicilan)} />
            <IntField label="Tenor contoh (bulan)" value={tenor} onChange={edit(setTenor)} />
            <MonthField label="Rencana cair" value={bulanCair} onChange={edit(setBulanCair)} options={months} />
            <MonthField label="Mulai mencicil" value={pertama} onChange={edit(setPertama)} options={months} />
          </div>
        </section>
        <Button type="submit" disabled={pending}>
          <Lightbulb className="size-4" aria-hidden />
          {pending ? "Menghitung…" : "Hitung saran"}
        </Button>
      </form>
      <div aria-live="polite" className="mt-4">
        {error ? (
          <p role="alert" className="text-sm font-medium text-danger">
            {error}
          </p>
        ) : null}
        {advice ? <AdviceResult advice={advice} canUse={canUse} onUse={onUse} /> : null}
      </div>
    </Card>
  );
}

function IncomeChecks({ incomes, failed, skipped, onToggle }: { incomes: FutureIncome[]; failed: boolean; skipped: string[]; onToggle: (platformId: string) => void }) {
  if (failed) return <p className="text-sm text-danger">Daftar pemasukan tambahan belum termuat, jadi semuanya ikut dihitung. Muat ulang halaman untuk memilihnya.</p>;
  if (incomes.length === 0) return null;
  return (
    <fieldset className="space-y-2">
      <legend className="text-sm font-semibold">Pemasukan tambahan yang dihitung</legend>
      <p className="text-xs text-muted">Hilangkan centang untuk melihat saran kalau uangnya tidak jadi masuk. Rencana Anda tidak berubah.</p>
      <ul className="space-y-1">
        {incomes.map(({ platformId, name, items }) => (
          <li key={platformId}>
            <label className="flex min-h-11 cursor-pointer items-center gap-3 rounded-lg px-1 py-1 text-sm">
              <RoundCheck label={`Hitung ${name}`} checked={!skipped.includes(platformId)} onCheckedChange={() => onToggle(platformId)} />
              <span className="min-w-0 flex-1">
                <span className="block truncate font-medium">{name}</span>
                <span className="block text-xs text-muted">
                  {items.length === 1 ? formatMonth(items[0].bulan) : `${items.length} bulan, ${formatMonth(items[0].bulan)} sampai ${formatMonth(items[items.length - 1].bulan)}`}
                </span>
              </span>
              <span className="shrink-0 tabular-nums text-muted">{formatRupiah(items.reduce((sum, i) => sum + i.nominal, 0))}</span>
            </label>
          </li>
        ))}
      </ul>
    </fieldset>
  );
}

function AdviceResult({ advice, canUse, onUse }: { advice: Advice; canUse: boolean; onUse: Props["onUse"] }) {
  const { best, without, buffer, slip, skipped, adjustments } = advice;
  const skippedNote = skipped.length > 0 ? <p className="text-sm font-medium">Dihitung tanpa {skipped.join(", ")}.</p> : null;
  const slipNote = slip > 0 ? `, sudah dikurangi kelepasan ${formatRupiah(slip)} per bulan` : "";
  const lowestWithout = `Tanpa pinjaman, saldo terendahnya ${formatRupiah(without.saldoTerendah.saldo)} di ${formatMonth(without.saldoTerendah.bulan)}${slipNote}.`;

  if (!best) {
    return (
      <div className="space-y-2 rounded-2xl bg-warning-soft p-4 text-warning">
        <p className="text-lg font-semibold">Satu pinjaman dengan syarat ini tidak menyelesaikannya.</p>
        {skippedNote}
        <p className="text-sm">
          Sampai pokok {formatRupiah(ADVICE_MAX)}, selalu ada bulan yang saldonya di bawah {formatRupiah(buffer)}. {lowestWithout}
        </p>
        <p className="text-sm">Coba tenor lebih panjang, cicilan lebih kecil, bulan cair lebih awal, atau kurangi pengeluaran di bulan itu.</p>
      </div>
    );
  }

  const { loan, result } = best;
  const limit = safeSlip(result.months, slip);
  const risk = extraIncomeRisk(result.months, loan);
  const rows: [string, string][] = loan
    ? [
        ["Uang yang diterima", formatRupiah(loan.cair)],
        ["Cicilan", `${formatRupiah(loan.cicilan)} × ${loan.tenor} bulan`],
        ["Biaya utang", formatRupiah(loan.cicilan * loan.tenor - loan.cair)],
      ]
    : [];
  rows.push([`Saldo terendah (${formatMonth(result.saldoTerendah.bulan)})`, formatRupiah(result.saldoTerendah.saldo)]);
  rows.push(["Batas aman kelepasan", `${formatRupiah(limit)} per bulan`]);

  return (
    <div className="space-y-4">
      <div className={cn("space-y-4 rounded-2xl p-4", loan ? "bg-accent-soft text-accent-text" : "bg-success-soft text-success")}>
        <div>
          <p className="text-lg font-semibold tabular-nums">{loan ? `Pinjam sekitar ${formatRupiah(loan.pokok)}` : "Tidak perlu pinjam"}</p>
          <p className="mt-0.5 text-sm">
            {loan
              ? `Nominal terkecil yang menjaga saldo tiap bulan di atas ${formatRupiah(buffer)}. ${lowestWithout}`
              : `Saldo Anda sudah selalu di atas ${formatRupiah(buffer)}${slipNote}.`}
          </p>
          {skippedNote}
        </div>
        <dl className="max-w-lg space-y-1.5 text-sm">
          {rows.map(([k, v]) => (
            <div key={k} className="flex items-baseline justify-between gap-4">
              <dt>{k}</dt>
              <dd className="text-right font-semibold tabular-nums">{v}</dd>
            </div>
          ))}
        </dl>
        <p className="text-xs">Kelepasan sampai batas itu setiap bulan selama {ADVICE_MONTHS} bulan masih tidak membuat saldo minus, tapi buffernya terpakai.</p>
      </div>
      {risk ? (
        <p className="rounded-2xl bg-warning-soft p-4 text-sm font-medium text-warning">
          Hitungan ini mengandalkan pemasukan tambahan yang belum masuk: {risk.sumber.map((s) => `${formatRupiah(s.nominal)} di ${formatMonth(s.bulan)}`).join(", ")}. Kalau tidak jadi masuk, saldo {formatMonth(risk.bulan)} jadi {formatRupiah(risk.saldo)}.
        </p>
      ) : null}
      {loan ? (
        <div>
          <Button variant="secondary" disabled={!canUse} onClick={() => onUse(loan, adjustments)}>
            Buka sebagai skenario
          </Button>
          {!canUse ? <p className="mt-2 text-xs text-muted">Sudah ada 4 skenario. Hapus satu dulu.</p> : null}
        </div>
      ) : null}
      <p className="text-xs text-muted">Perkiraan dari contoh penawaran. Cicilan sebenarnya bisa berbeda, jadi cek lagi dengan angka resmi sebelum mengambil pinjaman.</p>
    </div>
  );
}
