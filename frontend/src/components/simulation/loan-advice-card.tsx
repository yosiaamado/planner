"use client";

import { Lightbulb } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { describeError } from "@/lib/api/errors";
import { useMinimalPrincipal, useRunSimulation, type ScenarioInput, type ScenarioResult } from "@/lib/api/simulation";
import type { Month } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { ADVICE_MAX, ADVICE_MONTHS, ADVICE_STEP, DEFAULT_BUFFER, extraIncomeRisk, safeSlip, slipLines } from "@/lib/loan-advice";
import { addMonths, formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";
import { IntField, MoneyField, MonthField } from "./fields";
import type { Draft } from "./scenario-draft";

export type AdvisedLoan = { pokok: number; cair: number; cicilan: number; tenor: number; bulanCair: Month; bulanCicilanPertama: Month };
export type SlipLines = ScenarioInput["extraExpense"];

type Advice = {
  buffer: number;
  slip: number;
  without: ScenarioResult;
  /** `null` when no single loan on these terms keeps every month above the buffer. */
  best: { loan: AdvisedLoan | null; result: ScenarioResult } | null;
};

const scenario = (nama: string, extraExpense: ScenarioInput["extraExpense"], loans: ScenarioInput["loans"]): ScenarioInput => ({
  nama,
  excludeLoanIds: [],
  includeLoanIds: [],
  excludePlatformIds: [],
  overrides: [],
  extraIncome: [],
  extraExpense,
  loans,
});

type Props = { currentMonth: Month; months: Month[]; settingsBuffer?: number; example: Draft; canUse: boolean; onUse: (loan: AdvisedLoan, slips: SlipLines) => void };

export function LoanAdviceCard({ currentMonth, months, settingsBuffer, example, canUse, onUse }: Props) {
  const search = useMinimalPrincipal();
  const run = useRunSimulation();
  const [typedBuffer, setTypedBuffer] = useState<{ value: number | null } | null>(null);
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
      const base = (await run.mutateAsync([scenario("Tanpa pinjaman", [], [])])).results[0];
      const extra = slipLines(base.months.slice(0, ADVICE_MONTHS).map((m) => m.bulan), perMonth);
      const found = await search.mutateAsync({
        scenario: scenario("Saran", extra, [{ tipe: "institusi", nama: "Saran", pokok: ADVICE_STEP, scale: { refPokok: pokok, refCair: cair, refCicilan: cicilan }, ...timing }]),
        loanIndex: 0,
        step: ADVICE_STEP,
        maxPokok: ADVICE_MAX,
        buffer: floor,
      });
      const loan = found.found && found.pokok > 0 ? { pokok: found.pokok, cair: found.cair, cicilan: found.cicilan } : null;
      const { results } = await run.mutateAsync([
        scenario("Tanpa pinjaman", extra, []),
        ...(loan ? [scenario("Saran", extra, [{ tipe: "institusi" as const, nama: "Saran", ...loan, ...timing }])] : []),
      ]);
      setAdvice({
        buffer: floor,
        slip: perMonth,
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

function AdviceResult({ advice, canUse, onUse }: { advice: Advice; canUse: boolean; onUse: Props["onUse"] }) {
  const { best, without, buffer, slip } = advice;
  const slipNote = slip > 0 ? `, sudah dikurangi kelepasan ${formatRupiah(slip)} per bulan` : "";
  const lowestWithout = `Tanpa pinjaman, saldo terendahnya ${formatRupiah(without.saldoTerendah.saldo)} di ${formatMonth(without.saldoTerendah.bulan)}${slipNote}.`;

  if (!best) {
    return (
      <div className="space-y-2 rounded-2xl bg-warning-soft p-4 text-warning">
        <p className="text-lg font-semibold">Satu pinjaman dengan syarat ini tidak menyelesaikannya.</p>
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
          <Button variant="secondary" disabled={!canUse} onClick={() => onUse(loan, slipLines(without.months.slice(0, ADVICE_MONTHS).map((m) => m.bulan), slip))}>
            Buka sebagai skenario
          </Button>
          {!canUse ? <p className="mt-2 text-xs text-muted">Sudah ada 4 skenario. Hapus satu dulu.</p> : null}
        </div>
      ) : null}
      <p className="text-xs text-muted">Perkiraan dari contoh penawaran. Cicilan sebenarnya bisa berbeda, jadi cek lagi dengan angka resmi sebelum mengambil pinjaman.</p>
    </div>
  );
}
