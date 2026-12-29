import { cheapestByTenor, MAX_TENOR, type CheapestRange } from "@/lib/compare-offers";
import { formatRupiah } from "@/lib/format";
import { cn } from "@/lib/utils";
import type { Offer } from "./scenario-draft";

function join(names: string[]): string {
  return names.length < 2 ? names.join("") : `${names.slice(0, -1).join(", ")} dan ${names.at(-1)}`;
}

function rangeText({ from, to, cheapest }: CheapestRange, names: string[]): string {
  const when = to === MAX_TENOR ? `${from} bulan atau lebih` : from === to ? `${from} bulan` : `${from} sampai ${to} bulan`;
  const winners = join(cheapest.map((i) => names[i]));
  return cheapest.length === 1 ? `${when}: ${winners} paling murah` : `${when}: ${cheapest.length === names.length ? "semua sama" : `${winners} sama murahnya`}`;
}

/** Which of the filled-in loans costs least. Reads the form directly, so it follows every edit. */
export function OfferComparison({ offers }: { offers: Offer[] }) {
  const ranked = offers.map((o) => ({ ...o, cost: o.total - o.cair })).sort((x, y) => x.cost - y.cost);
  const least = ranked[0].cost;
  const winners = ranked.filter((r) => r.cost === least);
  const verdict =
    winners.length === offers.length
      ? "Semua tawaran sama biayanya."
      : winners.length > 1
        ? `${join(winners.map((w) => w.nama))} sama-sama paling murah.`
        : `${winners[0].nama} paling murah, hemat ${formatRupiah(ranked[1].cost - least)} dari pilihan berikutnya.`;

  const monthly = offers.flatMap((o) => (o.monthly ? [{ cair: o.cair, ...o.monthly }] : []));
  const sameTenor = monthly.length === offers.length && monthly.every((m) => m.tenor === monthly[0].tenor);
  const ranges = sameTenor ? cheapestByTenor(monthly) : [];
  const names = offers.map((o) => o.nama);

  return (
    <section aria-label="Perbandingan biaya" className="mt-5 space-y-4 rounded-2xl bg-accent-soft p-4 text-accent-text">
      <div>
        <p aria-live="polite" className="break-words text-lg font-semibold">
          {verdict}
        </p>
        <p className="mt-0.5 text-sm">{sameTenor ? `Biaya pada tenor ${monthly[0].tenor} bulan` : "Biaya sampai lunas"}, yaitu total yang dibayar dikurangi uang cair:</p>
      </div>
      <ol className="max-w-lg space-y-1.5 text-sm tabular-nums">
        {ranked.map((r) => (
          <li key={r.id} className={cn("flex items-baseline justify-between gap-3", r.cost === least && "font-semibold")}>
            <span className="min-w-0 break-words">
              {r.nama}
              <span className="block text-xs font-normal">
                cair {formatRupiah(r.cair)}
                {!sameTenor && r.monthly ? `, ${r.monthly.tenor} bulan` : ""}
              </span>
            </span>
            <span className="shrink-0 text-right">
              {formatRupiah(r.cost)}
              {r.cost > least ? <span className="block text-xs">lebih mahal {formatRupiah(r.cost - least)}</span> : null}
            </span>
          </li>
        ))}
      </ol>
      {offers.some((o) => o.cair !== offers[0].cair) ? <p className="text-xs">Uang cairnya tidak sama, jadi biaya yang lebih kecil bisa karena pinjamannya memang lebih kecil.</p> : null}
      {ranges.length > 0 ? (
        <div className="text-sm">
          <p className="font-medium">{ranges.length > 1 ? "Kalau tenornya lain:" : "Di tenor berapa pun:"}</p>
          <ul className="mt-1 space-y-0.5 tabular-nums">
            {ranges.map((r) => (
              <li key={r.from}>{rangeText(r, names)}</li>
            ))}
          </ul>
        </div>
      ) : null}
    </section>
  );
}
