"use client";

import { Plus, Scale, X } from "lucide-react";
import { useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { IconButton } from "@/components/ui/icon-button";
import { cheapestByTenor, MAX_OFFERS, MAX_TENOR, offerCost, type CheapestRange, type LoanOffer } from "@/lib/compare-offers";
import { formatRupiah } from "@/lib/format";
import { cn } from "@/lib/utils";
import { IntField, MoneyField } from "./fields";

type Draft = { id: number; cair: number | null; cicilan: number | null };

const letter = (i: number) => String.fromCharCode(65 + i);

function names(indexes: number[]): string {
  const l = indexes.map(letter);
  return l.length < 2 ? l.join("") : `${l.slice(0, -1).join(", ")} dan ${l.at(-1)}`;
}

function OfferInputs({ title, offer, onChange, onRemove }: { title: string; offer: Draft; onChange: (o: Draft) => void; onRemove?: () => void }) {
  return (
    <div role="group" aria-label={`Penawaran ${title}`} className="space-y-3 rounded-2xl border border-border p-4">
      <div className="flex min-h-9 items-center justify-between gap-2">
        <h3 className="text-sm font-semibold">Penawaran {title}</h3>
        {onRemove ? (
          <IconButton label={`Hapus penawaran ${title}`} variant="ghost" size="sm" onClick={onRemove}>
            <X className="size-4" aria-hidden />
          </IconButton>
        ) : null}
      </div>
      <MoneyField label={`Uang cair ${title}`} value={offer.cair} onChange={(cair) => onChange({ ...offer, cair })} />
      <MoneyField label={`Cicilan ${title} per bulan`} value={offer.cicilan} onChange={(cicilan) => onChange({ ...offer, cicilan })} />
    </div>
  );
}

function rangeText({ from, to, cheapest }: CheapestRange, all: number): string {
  const when = to === MAX_TENOR ? `${from} bulan atau lebih` : from === to ? `${from} bulan` : `${from} sampai ${to} bulan`;
  return cheapest.length === 1 ? `${when}: ${names(cheapest)} paling murah` : `${when}: ${cheapest.length === all ? "semua sama" : `${names(cheapest)} sama murahnya`}`;
}

function Result({ offers, tenor }: { offers: LoanOffer[]; tenor: number }) {
  const ranked = offers.map((o, i) => ({ i, cost: offerCost(o, tenor) })).sort((x, y) => x.cost - y.cost);
  const least = ranked[0].cost;
  const winners = ranked.filter((r) => r.cost === least).map((r) => r.i);
  const ranges = cheapestByTenor(offers);
  const verdict =
    winners.length === offers.length
      ? "Semua penawaran sama biayanya."
      : winners.length > 1
        ? `Penawaran ${names(winners)} sama-sama paling murah.`
        : `Penawaran ${letter(winners[0])} paling murah, hemat ${formatRupiah(ranked[1].cost - least)} dari pilihan berikutnya.`;
  return (
    <div className="space-y-4 rounded-2xl bg-accent-soft p-4 text-accent-text">
      <div>
        <p className="text-lg font-semibold">{verdict}</p>
        <p className="mt-0.5 text-sm">Biaya pada tenor {tenor} bulan, yaitu total cicilan dikurangi uang cair:</p>
      </div>
      <ol className="max-w-lg space-y-1.5 text-sm tabular-nums">
        {ranked.map((r) => (
          <li key={r.i} className={cn("flex items-baseline justify-between gap-3", r.cost === least && "font-semibold")}>
            <span>Penawaran {letter(r.i)}</span>
            <span className="text-right">
              {formatRupiah(r.cost)}
              {r.cost > least ? <span className="block text-xs">lebih mahal {formatRupiah(r.cost - least)}</span> : null}
            </span>
          </li>
        ))}
      </ol>
      <div className="text-sm">
        <p className="font-medium">{ranges.length > 1 ? "Kalau tenornya lain:" : "Di tenor berapa pun:"}</p>
        <ul className="mt-1 space-y-0.5 tabular-nums">
          {ranges.map((r) => (
            <li key={r.from}>{rangeText(r, offers.length)}</li>
          ))}
        </ul>
      </div>
    </div>
  );
}

export function BreakEvenCard() {
  const nextId = useRef(2);
  const [drafts, setDrafts] = useState<Draft[]>([
    { id: 0, cair: null, cicilan: null },
    { id: 1, cair: null, cicilan: null },
  ]);
  const [tenor, setTenor] = useState<number | null>(12);
  const [error, setError] = useState<string | null>(null);
  // The figures that were submitted, so editing the form does not reword an older result.
  const [asked, setAsked] = useState<{ offers: LoanOffer[]; tenor: number } | null>(null);

  function submit(e: React.FormEvent) {
    e.preventDefault();
    const offers = drafts.flatMap((d) => (d.cair && d.cicilan ? [{ cair: d.cair, cicilan: d.cicilan }] : []));
    if (offers.length < drafts.length) return setError("Isi uang cair dan cicilan untuk semua penawaran.");
    if (!tenor || tenor < 1 || tenor > MAX_TENOR) return setError(`Tenor harus antara 1 dan ${MAX_TENOR} bulan.`);
    setError(null);
    setAsked({ offers, tenor });
  }

  function remove(id: number) {
    setDrafts((list) => list.filter((d) => d.id !== id));
    // Letters shift after a removal, so an old result would name the wrong offer.
    setAsked(null);
  }

  return (
    <Card aria-labelledby="impas-title">
      <CardHeader
        title="Bandingkan penawaran"
        titleId="impas-title"
        description="Punya beberapa tawaran pinjaman dan bingung mana yang lebih murah? Isi uang cair dan cicilannya untuk melihat total biaya, dan di tenor berapa bulan pilihan termurahnya berganti. Kartu ini tidak terkait skenario di atas."
      />
      <form onSubmit={submit} className="space-y-4" noValidate>
        <div className="grid gap-4 md:grid-cols-2">
          {drafts.map((d, i) => (
            <OfferInputs
              key={d.id}
              title={letter(i)}
              offer={d}
              onChange={(o) => setDrafts((list) => list.map((x) => (x.id === o.id ? o : x)))}
              onRemove={i >= 2 ? () => remove(d.id) : undefined}
            />
          ))}
        </div>
        {drafts.length < MAX_OFFERS ? (
          <Button variant="secondary" onClick={() => setDrafts((list) => [...list, { id: nextId.current++, cair: null, cicilan: null }])}>
            <Plus className="size-4" aria-hidden />
            Tambah penawaran
          </Button>
        ) : (
          <p className="text-sm text-muted">Maksimal {MAX_OFFERS} penawaran.</p>
        )}
        <div className="max-w-40">
          <IntField label="Tenor (bulan)" value={tenor} onChange={setTenor} hint="Sama untuk semua." />
        </div>
        <Button type="submit">
          <Scale className="size-4" aria-hidden />
          Bandingkan
        </Button>
      </form>
      <div aria-live="polite" className="mt-4">
        {error ? (
          <p role="alert" className="text-sm font-medium text-danger">
            {error}
          </p>
        ) : asked ? (
          <Result offers={asked.offers} tenor={asked.tenor} />
        ) : null}
      </div>
    </Card>
  );
}
