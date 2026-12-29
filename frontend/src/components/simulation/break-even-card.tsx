"use client";

import { Scale } from "lucide-react";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { describeError } from "@/lib/api/errors";
import { useBreakEven } from "@/lib/api/simulation";
import { formatRupiah } from "@/lib/format";
import { IntField, MoneyField } from "./fields";

type Offer = { cair: number | null; cicilan: number | null };

function OfferInputs({ title, offer, onChange }: { title: string; offer: Offer; onChange: (o: Offer) => void }) {
  return (
    <div role="group" aria-label={`Penawaran ${title}`} className="space-y-3 rounded-2xl border border-border p-4">
      <h3 className="text-sm font-semibold">Penawaran {title}</h3>
      <MoneyField label={`Uang cair ${title}`} value={offer.cair} onChange={(cair) => onChange({ ...offer, cair })} />
      <MoneyField label={`Cicilan ${title} per bulan`} value={offer.cicilan} onChange={(cicilan) => onChange({ ...offer, cicilan })} />
    </div>
  );
}

type Asked = { a: { cair: number; cicilan: number }; b: { cair: number; cicilan: number } };

function breakEvenText(months: number | null, { a, b }: Asked): string {
  if (months === null) return "Cicilan keduanya sama, jadi selisih biayanya tetap di tenor berapa pun.";
  const [longer, shorter] = a.cicilan < b.cicilan ? ["A", "B"] : ["B", "A"];
  if (months <= 0) return `Penawaran ${longer} lebih murah di tenor berapa pun.`;
  const at = `${months.toLocaleString("id-ID", { maximumFractionDigits: 2 })} bulan`;
  return `Titik impas ${at}: di bawah itu ${shorter} lebih murah, di atas itu ${longer} lebih murah.`;
}

export function BreakEvenCard() {
  const [a, setA] = useState<Offer>({ cair: null, cicilan: null });
  const [b, setB] = useState<Offer>({ cair: null, cicilan: null });
  const [tenor, setTenor] = useState<number | null>(12);
  const [error, setError] = useState<string | null>(null);
  const mutation = useBreakEven();
  const r = mutation.data;
  // The figures that were submitted, so editing the form does not reword an older result.
  const asked = mutation.variables;

  function submit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    if (!a.cair || !a.cicilan || !b.cair || !b.cicilan) return setError("Isi uang cair dan cicilan untuk kedua penawaran.");
    if (!tenor || tenor < 1 || tenor > 120) return setError("Tenor harus antara 1 dan 120 bulan.");
    mutation.mutate({ a: { cair: a.cair, cicilan: a.cicilan }, b: { cair: b.cair, cicilan: b.cicilan }, tenorBulan: tenor });
  }

  const verdict = r ? (r.cheaper === "sama" ? "Kedua penawaran sama mahal." : `Penawaran ${r.cheaper.toUpperCase()} lebih murah ${formatRupiah(Math.abs(r.costA - r.costB))}.`) : null;

  return (
    <Card aria-labelledby="impas-title">
      <CardHeader title="Bandingkan dua penawaran" titleId="impas-title" description="Punya dua tawaran pinjaman dan bingung mana yang lebih murah? Isi keduanya untuk melihat total biayanya, dan di tenor berapa bulan pilihan termurahnya berganti. Kartu ini tidak terkait skenario di atas." />
      <form onSubmit={submit} className="space-y-4" noValidate>
        <div className="grid gap-4 md:grid-cols-2">
          <OfferInputs title="A" offer={a} onChange={setA} />
          <OfferInputs title="B" offer={b} onChange={setB} />
        </div>
        <div className="max-w-40">
          <IntField label="Tenor (bulan)" value={tenor} onChange={setTenor} hint="Sama untuk keduanya." />
        </div>
        <Button type="submit" disabled={mutation.isPending}>
          <Scale className="size-4" aria-hidden />
          {mutation.isPending ? "Menghitung…" : "Bandingkan"}
        </Button>
      </form>
      <div aria-live="polite" className="mt-4">
        {error || mutation.isError ? (
          <p role="alert" className="text-sm font-medium text-danger">
            {error ?? describeError(mutation.error)}
          </p>
        ) : null}
        {r && asked ? (
          <div className="space-y-2 rounded-2xl bg-accent-soft p-4 text-accent-text">
            <p className="text-lg font-semibold">{verdict}</p>
            <p className="text-sm tabular-nums">
              Pada tenor {asked.tenorBulan} bulan, biaya A {formatRupiah(r.costA)} dan B {formatRupiah(r.costB)} (total cicilan dikurangi uang cair).
            </p>
            <p className="text-sm tabular-nums">{breakEvenText(r.breakEvenMonths, asked)}</p>
          </div>
        ) : null}
      </div>
    </Card>
  );
}
