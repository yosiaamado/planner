import { describe, expect, it } from "vitest";
import { defaultBudgetMonth } from "./budget-month";

describe("defaultBudgetMonth", () => {
  it("moves gaji on or after the cut-off to next month (year rollover)", () => {
    expect(defaultBudgetMonth("2026-12-28", "pemasukan", 25)).toBe("2027-01");
    expect(defaultBudgetMonth("2026-12-25", "pemasukan", 25)).toBe("2027-01");
  });
  it("keeps gaji before the cut-off in the same month", () => {
    expect(defaultBudgetMonth("2026-12-24", "pemasukan", 25)).toBe("2026-12");
  });
  it("only applies to jenis pemasukan", () => {
    expect(defaultBudgetMonth("2026-12-28", "cicilan_utang", 25)).toBe("2026-12");
    expect(defaultBudgetMonth("2026-12-28", "pemasukan_tambahan", 25)).toBe("2026-12");
  });
  it("reads the cut-off from settings", () => {
    expect(defaultBudgetMonth("2026-12-21", "pemasukan", 20)).toBe("2027-01");
    expect(defaultBudgetMonth("2026-12-19", "pemasukan", 20)).toBe("2026-12");
  });
});
