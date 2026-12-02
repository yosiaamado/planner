import { describe, expect, it } from "vitest";
import { balanceCheckWindow, shouldRemindBalanceCheck } from "./balance-check";

describe("shouldRemindBalanceCheck window", () => {
  it.each([
    [25, "2026-12-21", false],
    [25, "2026-12-22", true],
    [25, "2026-12-25", true],
    [25, "2026-12-26", false],
    [2, "2026-11-28", false],
    [2, "2026-11-29", true],
    [2, "2026-12-02", true],
    [2, "2026-12-03", false],
  ])("batas %i, today %s, no adjustment -> %s", (batas, today, expected) => {
    expect(shouldRemindBalanceCheck(today, batas, null)).toBe(expected);
  });

  it("stops reminding once an adjustment falls inside the window", () => {
    expect(shouldRemindBalanceCheck("2026-12-24", 25, "2026-12-22")).toBe(false);
    expect(shouldRemindBalanceCheck("2026-12-24", 25, "2026-12-21")).toBe(true);
  });

  it("returns the window across a month boundary", () => {
    expect(balanceCheckWindow("2026-11-30", 2)).toEqual({ start: "2026-11-29", end: "2026-12-02" });
    expect(balanceCheckWindow("2026-12-10", 25)).toBeNull();
  });
});

describe("balance-check edge cases", () => {
  it.each([
    [2, "2026-12-29", false],
    [2, "2026-12-30", true],
    [2, "2027-01-02", true],
    [2, "2027-01-03", false],
    [1, "2027-02-26", true],
    [1, "2027-02-25", false],
  ])("batas %i, today %s across year/short-month boundary -> %s", (batas, today, expected) => {
    expect(shouldRemindBalanceCheck(today, batas, null)).toBe(expected);
  });


});
