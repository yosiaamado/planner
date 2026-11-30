import { describe, expect, it } from "vitest";
import { draftToInput, inputToDraft, newDraft } from "./scenario-draft";

const base = () => newDraft(0, "2026-12");

describe("draftToInput", () => {
  it("builds a scale loan with the reference offer", () => {
    const d = { ...base(), kind: "skala" as const, pokok: 20_000_000, refPokok: 16_000_000, refCair: 15_000_000, refCicilan: 1_500_000 };
    const r = draftToInput(d);
    expect(r.ok && r.input.loans[0]).toMatchObject({ tipe: "institusi", pokok: 20_000_000, scale: { refPokok: 16_000_000, refCair: 15_000_000, refCicilan: 1_500_000 }, tenorBulan: 12 });
  });

  it("sends empty lists when options are cleared", () => {
    const d = { ...base(), tanpaThr: false, excludeLoanIds: [], includeLoanIds: [] };
    const r = draftToInput(d, { thrPlatformId: "p-thr" });
    expect(r.ok && r.input).toMatchObject({ excludePlatformIds: [], loans: [], overrides: [], extraIncome: [], extraExpense: [] });
  });

  it("excludes the THR platform only when the toggle is on", () => {
    const r = draftToInput({ ...base(), tanpaThr: true }, { thrPlatformId: "p-thr" });
    expect(r.ok && r.input.excludePlatformIds).toEqual(["p-thr"]);
  });

  it("rejects incomplete or inconsistent loans", () => {
    expect(draftToInput({ ...base(), kind: "institusi", pokok: 10_000_000, cair: 11_000_000, cicilan: 1 })).toMatchObject({ ok: false });
    expect(draftToInput({ ...base(), kind: "pribadi", cair: 3_000_000, totalKembali: 2_500_000 })).toMatchObject({ ok: false });
    expect(draftToInput({ ...base(), kind: "institusi", pokok: 10, cair: 5, cicilan: 1, tenor: 0 })).toMatchObject({ ok: false });
  });

  it("rejects duplicate overrides for one platform and month", () => {
    const o = { id: "a", platformId: "p-hidup", bulan: "2027-01", nominal: 1 };
    const r = draftToInput({ ...base(), overrides: [o, { ...o, id: "b" }] });
    expect(r).toMatchObject({ ok: false });
  });

  it("allows an override of 0 (delete that month's plan)", () => {
    const r = draftToInput({ ...base(), overrides: [{ id: "a", platformId: "p-hidup", bulan: "2027-01", nominal: 0 }] });
    expect(r.ok && r.input.overrides).toEqual([{ platformId: "p-hidup", bulan: "2027-01", nominal: 0 }]);
  });

  it("round-trips through a saved scenario", () => {
    const d = { ...base(), nama: "Uji", kind: "pribadi" as const, cair: 3_000_000, totalKembali: 3_600_000, bulanKembali: "2027-02", includeLoanIds: ["l-2"] };
    const r = draftToInput(d);
    if (!r.ok) throw new Error(r.error);
    const back = inputToDraft(r.input, "Uji", 0, "2026-12");
    expect(back).toMatchObject({ kind: "pribadi", cair: 3_000_000, totalKembali: 3_600_000, bulanKembali: "2027-02", includeLoanIds: ["l-2"] });
  });
});
