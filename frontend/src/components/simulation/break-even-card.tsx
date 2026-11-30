"use client";

import { Scale } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { describeError } from "@/lib/api/errors";
import { useBreakEven } from "@/lib/api/simulation";
import { formatRupiah } from "@/lib/format";
import { IntField, MoneyField } from "./fields";

type Offer = { cair: number | null; cicilan: number | null };

function OfferInputs({ title, offer, onChange }: { title: string; offer: Offer; onChange: (o: Offer) => void }) {
  return (
    <fieldset className="space-y-3 rounded-xl bg-surface-2 p-4">
      <legend className="px-1 text-sm font-semibold">{title}</legend>
      <MoneyField label={`Uang cair ${title}`} value={offer.cair} onChange={(cair) => onChange({ ...offer, cair })} />
      <MoneyField label={`Cicilan ${title} per bulan`} value={offer.cicilan} onChange={(cicilan) => onChange({ ...offer, cicilan })} />
    </fieldset>
  );
}

export function BreakEvenCard() {
  const [a, setA] = useState<Offer>({ cair: null, cicilan: null });
  const [b, setB] = useState<Offer>({ cair: null, cicilan: null });
  const [tenor, setTenor] = useState<number | null>(12);
  const [error, setError] = useState<string | null>(null);
  const mutation = useBreakEven();
  const r = mutation.data;

  function submit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    if (!a.cair || !a.cicilan || !b.cair || !b.cicilan) return setError("Isi uang cair dan cicilan untuk kedua penawaran.");
    if (!tenor || tenor < 1 || tenor > 120) return setError("Tenor harus antara 1 dan 120 bulan.");
    mutation.mutate({ a: { cair: a.cair, cicilan: a.cicilan }, b: { cair: b.cair, cicilan: b.cicilan }, tenorBulan: tenor });
  }

  const verdict = r ? (r.cheaper === "sama" ? "Kedua penawaran sama mahal." : `Penawaran ${r.cheaper.toUpperCase()} lebih murah ${formatRupiah(Math.abs(r.costA - r.costB))}.`) : null;

  return (
    <section aria-labelledby="impas-title" className="rounded-2xl border border-border bg-surface p-5">
      <h2 id="impas-title" className="text-base font-semibold">
        Titik impas dua penawaran
      </h2>
      <p className="text-sm text-muted">Pada tenor berapa dua penawaran sama mahal. Cocok untuk membandingkan uang cair lebih besar dengan cicilan lebih besar.</p>
      <form onSubmit={submit} className="mt-4 space-y-4" noValidate>
        <div className="grid gap-4 md:grid-cols-2">
          <OfferInputs title="A" offer={a} onChange={setA} />
          <OfferInputs title="B" offer={b} onChange={setB} />
        </div>
        <div className="max-w-40">
          <IntField label="Tenor (bulan)" value={tenor} onChange={setTenor} />
        </div>
        <Button type="submit" disabled={mutation.isPending}>
          <Scale className="size-4" aria-hidden />
          {mutation.isPending ? "Menghitung…" : "Hitung titik impas"}
        </Button>
      </form>
      <div aria-live="polite" className="mt-4">
        {error || mutation.isError ? (
          <p role="alert" className="text-sm font-medium text-danger">
            {error ?? describeError(mutation.error)}
          </p>
        ) : null}
        {r ? (
          <div className="space-y-2 rounded-xl bg-accent-soft p-4 text-accent-text">
            <p className="text-xs font-semibold uppercase tracking-wider">Titik impas</p>
            <p className="text-2xl font-semibold tabular-nums">
              {r.breakEvenMonths === null ? "Tidak ada" : `${r.breakEvenMonths.toLocaleString("id-ID", { maximumFractionDigits: 2 })} bulan`}
            </p>
            <p className="text-sm">
              {r.breakEvenMonths === null ? "Cicilan kedua penawaran sama, jadi selisih biayanya tetap di setiap tenor." : null}
              Pada tenor {tenor} bulan, total biaya A {formatRupiah(r.costA)} dan B {formatRupiah(r.costB)}. {verdict}
            </p>
          </div>
        ) : null}
      </div>
    </section>
  );
}
