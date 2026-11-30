import { describe, expect, it } from "vitest";
import { formatNominalInput, maskNominal, parseNominal, parseSignedNominal } from "./nominal-input";

describe("parseNominal", () => {
  it("strips currency formatting", () => {
    expect(parseNominal("Rp 1.320.000")).toBe(1320000);
    expect(parseNominal("0")).toBe(0);
  });
  it("returns null for empty or non-numeric input", () => {
    expect(parseNominal("")).toBeNull();
    expect(parseNominal("abc")).toBeNull();
  });
  it("round-trips through the display format", () => {
    expect(formatNominalInput(1320000)).toBe("1.320.000");
    expect(formatNominalInput(null)).toBe("");
  });
});

describe("signed nominal", () => {
  it("keeps a lone minus while typing and parses negatives", () => {
    expect(maskNominal("-", true)).toBe("-");
    expect(maskNominal("-2100000", true)).toBe("-2.100.000");
    expect(parseSignedNominal("-2.100.000")).toBe(-2100000);
    expect(parseSignedNominal("-")).toBeNull();
  });
  it("drops the minus when negatives are not allowed", () => {
    expect(maskNominal("-500", false)).toBe("500");
  });
});
