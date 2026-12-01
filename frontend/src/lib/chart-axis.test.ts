import { describe, expect, it } from "vitest";
import { niceAxis } from "./chart-axis";

describe("niceAxis", () => {
  it("uses round steps that include zero when the series dips below it", () => {
    const { domain, ticks } = niceAxis(-1_480_000, 28_500_000, 500_000);
    expect(ticks).toContain(0);
    expect(ticks.length).toBeLessThanOrEqual(7);
    expect(ticks.every((t) => t % 5_000_000 === 0)).toBe(true);
    expect(domain[0]).toBeLessThanOrEqual(-1_480_000);
    expect(domain[1]).toBeGreaterThanOrEqual(28_500_000);
  });

  it("widens the step for large ranges and keeps the buffer inside the domain", () => {
    const { domain, ticks } = niceAxis(0, 140_000_000, 500_000);
    expect(ticks.length).toBeLessThanOrEqual(7);
    expect(ticks.every((t) => t % 10_000_000 === 0)).toBe(true);
    expect(domain[1]).toBeGreaterThanOrEqual(140_000_000);
  });

  it("does not collapse on an all-zero series", () => {
    const { ticks } = niceAxis(0, 0, 0);
    expect(ticks.length).toBeGreaterThan(1);
  });
});
