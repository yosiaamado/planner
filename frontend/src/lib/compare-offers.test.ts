import { describe, expect, it } from "vitest";
import { cheapestByTenor, offerCost } from "./compare-offers";

const A = { cair: 12_000_000, cicilan: 1_500_000 };
const B = { cair: 18_000_000, cicilan: 2_000_000 };

describe("compare offers", () => {
  it("costs the instalments minus the money received", () => {
    expect(offerCost(A, 12)).toBe(6_000_000);
  });
  it("finds where the cheapest offer changes, including the month they tie", () => {
    expect(cheapestByTenor([A, B])).toEqual([
      { from: 1, to: 11, cheapest: [1] },
      { from: 12, to: 12, cheapest: [0, 1] },
      { from: 13, to: 120, cheapest: [0] },
    ]);
  });
  it("handles more than two offers and one that always wins", () => {
    expect(cheapestByTenor([A, B, { cair: 20_000_000, cicilan: 1_000_000 }])).toEqual([{ from: 1, to: 120, cheapest: [2] }]);
  });
});
