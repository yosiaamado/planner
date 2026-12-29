export type LoanOffer = { cair: number; cicilan: number };

export const MAX_OFFERS = 4;
export const MAX_TENOR = 120;

/** Total instalments minus the money received. */
export function offerCost(o: LoanOffer, tenor: number): number {
  return o.cicilan * tenor - o.cair;
}

export type CheapestRange = { from: number; to: number; cheapest: number[] };

/** Which offers (by index) cost least for every tenor from 1 to `max` months, with equal neighbours merged. */
export function cheapestByTenor(offers: LoanOffer[], max = MAX_TENOR): CheapestRange[] {
  const ranges: CheapestRange[] = [];
  for (let t = 1; t <= max; t++) {
    const costs = offers.map((o) => offerCost(o, t));
    const least = Math.min(...costs);
    const cheapest = costs.flatMap((c, i) => (c === least ? [i] : []));
    const last = ranges.at(-1);
    if (last && last.cheapest.join() === cheapest.join()) last.to = t;
    else ranges.push({ from: t, to: t, cheapest });
  }
  return ranges;
}
