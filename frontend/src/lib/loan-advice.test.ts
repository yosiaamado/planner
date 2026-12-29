import { describe, expect, it } from "vitest";
import type { ScenarioResult } from "@/lib/api/simulation";
import { extraIncomeRisk, safeSlip, slipLines } from "./loan-advice";

const none = { pemasukan: 0, pemasukan_tambahan: 0, biaya_tetap: 0, pengeluaran_rutin: 0, cicilan_utang: 0 };
const month = (bulan: string, saldo: number, extra = 0, received = 0): ScenarioResult["months"][number] => ({
  bulan, saldo, masuk: 0, keluar: 0, status: "aman", lines: [], penyesuaian: 0, keTabungan: 0,
  byJenis: { ...none, pemasukan_tambahan: extra }, terbayar: { ...none, pemasukan_tambahan: received },
});

describe("loan advice", () => {
  it("adds the slip to every month and nothing when it is zero", () => {
    expect(slipLines(["2027-01", "2027-02"], 500_000)).toHaveLength(2);
    expect(slipLines(["2027-01"], 0)).toEqual([]);
  });

  it("finds the monthly slip the tightest month can carry, because slips add up", () => {
    const months = [month("2027-01", 1_497_495), month("2027-02", 6_047_034), month("2027-03", 4_567_739), month("2027-04", 3_275_519), month("2027-05", 3_528_472)];
    expect(safeSlip(months, 0)).toBe(700_000);
    expect(safeSlip(months.map((m, i) => ({ ...m, saldo: m.saldo - 200_000 * (i + 1) })), 200_000)).toBe(700_000);
    expect(safeSlip([month("2027-01", -5)], 0)).toBe(0);
  });

  it("warns when a month only holds thanks to extra income that has not arrived", () => {
    const loan = { bulanCair: "2027-01", cair: 5_940_000 };
    const months = [month("2027-01", 1_497_495, 5_940_000), month("2027-02", 6_047_034, 7_291_667)];
    expect(extraIncomeRisk(months, loan)).toEqual({ sumber: [{ bulan: "2027-02", nominal: 7_291_667 }], bulan: "2027-02", saldo: -1_244_633 });
    expect(extraIncomeRisk([months[0], month("2027-02", 6_047_034, 7_291_667, 7_291_667)], loan)).toBeNull();
  });
});
