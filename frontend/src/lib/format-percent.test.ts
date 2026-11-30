import { describe, expect, it } from "vitest";
import { formatPercent } from "./format";

describe("formatPercent", () => {
  it("formats fractions with a decimal comma", () => {
    expect(formatPercent(0.0292285)).toBe("2,92%");
    expect(formatPercent(0.41299)).toBe("41,30%");
    expect(formatPercent(0)).toBe("0,00%");
  });
});
