import { describe, expect, it } from "vitest";
import { budgetMonthOf, budgetPeriod, formatBudgetPeriod } from "./budget-month";

describe("budget month", () => {
  it("starts on payday, year rollover included", () => {
    expect(budgetMonthOf("2026-12-27", 28)).toBe("2026-12");
    expect(budgetMonthOf("2026-12-28", 28)).toBe("2027-01");
    expect(budgetMonthOf("2027-01-27", 28)).toBe("2027-01");
  });
  it("reads the cut-off from settings", () => {
    expect(budgetMonthOf("2026-12-19", 20)).toBe("2026-12");
    expect(budgetMonthOf("2026-12-21", 20)).toBe("2027-01");
  });
  it("spans payday to the day before the next one", () => {
    expect(budgetPeriod("2027-01", 28)).toEqual({ mulai: "2026-12-28", selesai: "2027-01-27" });
    expect(budgetPeriod("2027-03", 1)).toEqual({ mulai: "2027-02-01", selesai: "2027-02-28" });
    expect(formatBudgetPeriod("2027-01", 28)).toBe("28 Des – 27 Jan");
  });
});
