import { describe, expect, it } from "vitest";
import { formatMonth, formatMonthShort, formatRupiah, formatRupiahShort } from "./format";

describe("formatRupiah", () => {
  it("formats positive and negative", () => {
    expect(formatRupiah(8750000)).toBe("Rp8.750.000");
    expect(formatRupiah(-1450200)).toBe("-Rp1.450.200");
    expect(formatRupiah(-0.4)).toBe("Rp0");
    expect(formatRupiah(0)).toBe("Rp0");
  });
});

describe("formatRupiahShort", () => {
  it("abbreviates by magnitude", () => {
    expect(formatRupiahShort(2345670)).toBe("2,35 jt");
    expect(formatRupiahShort(18400000)).toBe("18,4 jt");
    expect(formatRupiahShort(500000)).toBe("500 rb");
    expect(formatRupiahShort(1350000000)).toBe("1,35 M");
    expect(formatRupiahShort(999)).toBe("Rp999");
    expect(formatRupiahShort(-1450200)).toBe("-1,45 jt");
    expect(formatRupiahShort(27340000)).toBe("27,34 jt");
  });

  it("picks the unit after rounding and never prints a minus for zero", () => {
    expect(formatRupiahShort(999_999)).toBe("1 jt");
    expect(formatRupiahShort(999_995_000)).toBe("1 M");
    expect(formatRupiahShort(994_000)).toBe("994 rb");
    expect(formatRupiahShort(-0.4)).toBe("Rp0");
    expect(formatRupiahShort(-999_999)).toBe("-1 jt");
  });
});

describe("formatMonth", () => {
  it("uses Indonesian month names", () => {
    expect(formatMonth("2027-01")).toBe("Januari 2027");
    expect(formatMonthShort("2027-01")).toBe("Jan 2027");
    expect(formatMonth("2026-12")).toBe("Desember 2026");
  });
});
