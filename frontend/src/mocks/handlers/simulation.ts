import { http, HttpResponse } from "msw";
import type { ScenarioInput, ScenarioLoan, ScenarioResult, SavedScenario } from "@/lib/api/simulation";
import type { Jenis, Month } from "@/lib/api/types";
import { addMonths } from "@/lib/month";
import { settings } from "../fixtures";
import { state } from "./state";
import { buildRows, statusOf } from "./summary";

const scenarios: SavedScenario[] = [];

export function resetSimulationMock() {
  scenarios.length = 0;
}

// The API writes out every loan field, with null for the ones that do not apply.
function withNulls(loan: ScenarioLoan): ScenarioLoan {
  const empty = { pokok: null, cicilan: null, scale: null, tenorBulan: null, bulanCicilanPertama: null, totalKembali: null, jadwalKembali: null, platformCairId: null, platformCicilanId: null };
  return { ...empty, ...loan } as unknown as ScenarioLoan;
}

function resolve(loan: ScenarioLoan) {
  if (loan.tipe === "pribadi") return { pokok: loan.cair, cair: loan.cair, cicilan: 0 };
  if ("scale" in loan) {
    const { refPokok, refCair, refCicilan } = loan.scale;
    return { pokok: loan.pokok, cair: Math.round((loan.pokok * refCair) / refPokok), cicilan: Math.round((loan.pokok * refCicilan) / refPokok) };
  }
  return { pokok: loan.pokok, cair: loan.cair, cicilan: loan.cicilan };
}

// Rough stand-in for the server engine: same inputs, same shape, numbers match Seed §4 / PRD §9.3.
export function runScenario(input: ScenarioInput): ScenarioResult {
  const rows = buildRows("proyeksi");
  const delta = new Map<Month, Record<Jenis, number>>();
  const add = (bulan: Month, jenis: Jenis, n: number) => {
    const cur = delta.get(bulan) ?? { pemasukan: 0, pemasukan_tambahan: 0, biaya_tetap: 0, pengeluaran_rutin: 0, cicilan_utang: 0 };
    cur[jenis] += n;
    delta.set(bulan, cur);
  };
  if (input.excludeLoanIds.includes("l-1")) {
    add("2026-12", "pemasukan_tambahan", -15000000);
    for (let i = 0; i < 12; i++) add(addMonths("2027-01", i), "cicilan_utang", -1500000);
  }
  if (input.includeLoanIds.includes("l-2")) {
    add("2026-12", "pemasukan_tambahan", 3000000);
    add("2027-02", "cicilan_utang", 3600000);
  }
  for (const e of input.extraIncome) add(e.bulan, "pemasukan_tambahan", e.nominal);
  for (const e of input.extraExpense) add(e.bulan, "pengeluaran_rutin", e.nominal);
  for (const o of input.overrides) {
    const cell = state.planCells.find((c) => c.platformId === o.platformId && c.bulan === o.bulan);
    const jenis = state.platforms.find((p) => p.id === o.platformId)?.jenis;
    if (jenis) add(o.bulan, jenis, o.nominal - (cell ? cell.manual + cell.loan : 0));
  }
  const resolved = input.loans.map(resolve);
  input.loans.forEach((loan, i) => {
    add(loan.bulanCair, "pemasukan_tambahan", resolved[i].cair);
    if (loan.tipe === "pribadi") for (const j of loan.jadwalKembali) add(j.bulan, "cicilan_utang", j.nominal);
    else for (let k = 0; k < loan.tenorBulan; k++) add(addMonths(loan.bulanCicilanPertama, k), "cicilan_utang", resolved[i].cicilan);
  });

  let saldo = settings.saldoAwal;
  const months = rows.map((r) => {
    const d = delta.get(r.bulan);
    const byJenis = {
      pemasukan: r.byJenis.pemasukan + (d?.pemasukan ?? 0),
      pemasukan_tambahan: r.byJenis.pemasukan_tambahan + (d?.pemasukan_tambahan ?? 0),
      biaya_tetap: r.byJenis.biaya_tetap + (d?.biaya_tetap ?? 0),
      pengeluaran_rutin: r.byJenis.pengeluaran_rutin + (d?.pengeluaran_rutin ?? 0),
      cicilan_utang: r.byJenis.cicilan_utang + (d?.cicilan_utang ?? 0),
    };
    const masuk = byJenis.pemasukan + byJenis.pemasukan_tambahan;
    const keluar = byJenis.biaya_tetap + byJenis.pengeluaran_rutin + byJenis.cicilan_utang;
    saldo += masuk - keluar;
    return { bulan: r.bulan, masuk, keluar, saldo, status: statusOf(saldo, settings.bufferMinimum), byJenis, lines: [], terbayar: { pemasukan: 0, pemasukan_tambahan: 0, biaya_tetap: 0, pengeluaran_rutin: 0, cicilan_utang: 0 }, penyesuaian: 0, keTabungan: 0 };
  });
  const lowest = months.reduce((m, x) => (x.saldo < m.saldo ? x : m), months[0]);
  const costs = input.loans.map((loan, i) => ({
    nama: loan.nama,
    biaya: loan.tipe === "pribadi" ? loan.totalKembali - loan.cair : resolved[i].cicilan * loan.tenorBulan - resolved[i].cair,
  }));
  const extra = input.includeLoanIds.includes("l-2") ? 1500000 : 0;
  return {
    months,
    saldoTerendah: { bulan: lowest.bulan, saldo: lowest.saldo },
    bulanMinus: months.filter((m) => m.saldo < 0).length,
    bulanDiBawahBuffer: months.filter((m) => m.saldo >= 0 && m.saldo < settings.bufferMinimum).length,
    totalBiayaUtang: costs.reduce((s, c) => s + c.biaya, 0) + extra,
    biayaPerPinjaman: costs,
    cicilan: input.loans.flatMap((loan, i) =>
      loan.tipe === "pribadi" ? [] : [{ nama: loan.nama, cicilanPerBulan: resolved[i].cicilan, persenGaji: resolved[i].cicilan / settings.gajiDefault }],
    ),
    saldoAkhir: { bulan: months.at(-1)!.bulan, saldo: months.at(-1)!.saldo },
    loans: input.loans.map((loan, i) => ({ nama: loan.nama, ...resolved[i] })),
  };
}

function withPokok(input: ScenarioInput, index: number, pokok: number): ScenarioInput {
  return { ...input, loans: input.loans.map((l, i) => (i === index && "scale" in l ? { ...l, pokok } : l)) };
}

export const simulationHandlers = [
  http.post("*/api/simulations/run", async ({ request }) => {
    const { scenarios: list } = (await request.json()) as { scenarios: ScenarioInput[] };
    return HttpResponse.json({ results: list.map(runScenario) });
  }),
  http.post("*/api/simulations/minimal-principal", async ({ request }) => {
    const b = (await request.json()) as { scenario: ScenarioInput; loanIndex: number; step: number; maxPokok: number; buffer?: number };
    let checked = 0;
    for (let p = 0; p <= b.maxPokok; p += b.step) {
      checked++;
      const r = runScenario(p === 0 ? { ...b.scenario, loans: b.scenario.loans.filter((_, i) => i !== b.loanIndex) } : withPokok(b.scenario, b.loanIndex, p));
      if (r.saldoTerendah.saldo >= (b.buffer ?? settings.bufferMinimum)) {
        if (p === 0) return HttpResponse.json({ found: true, pokok: 0, cair: 0, cicilan: 0, saldoTerendah: r.saldoTerendah, checked });
        const loan = r.loans[b.loanIndex];
        return HttpResponse.json({ found: true, pokok: p, cair: loan.cair, cicilan: loan.cicilan, saldoTerendah: r.saldoTerendah, checked });
      }
    }
    return HttpResponse.json({ found: false, pokok: null, cair: null, cicilan: null, saldoTerendah: null, checked });
  }),
  http.post("*/api/simulations/apply", async ({ request }) => {
    const b = (await request.json()) as { scenario: ScenarioInput; loanIndexes: number[] };
    const missing = b.loanIndexes.some((i) => !b.scenario.loans[i]?.platformCairId || !b.scenario.loans[i]?.platformCicilanId);
    if (missing) {
      return HttpResponse.json(
        { type: "/errors/apply-platform-required", title: "Platform wajib", status: 422, detail: "Pilih platform pencairan dan cicilan.", code: "APPLY_PLATFORM_REQUIRED" },
        { status: 422, headers: { "Content-Type": "application/problem+json" } },
      );
    }
    return HttpResponse.json({ createdLoanIds: b.loanIndexes.map((i) => `l-new-${i}`), cancelledLoanIds: [] }, { status: 201 });
  }),
  http.get("*/api/scenarios", () => HttpResponse.json(scenarios)),
  http.post("*/api/scenarios", async ({ request }) => {
    const b = (await request.json()) as { nama: string; input: ScenarioInput };
    const r = runScenario(b.input);
    const now = new Date().toISOString();
    const saved: SavedScenario = {
      id: `sc-${scenarios.length + 1}`,
      nama: b.nama,
      input: { ...b.input, loans: b.input.loans.map(withNulls) },
      hasilRingkas: { saldoTerendah: r.saldoTerendah, bulanMinus: r.bulanMinus, bulanDiBawahBuffer: r.bulanDiBawahBuffer, totalBiayaUtang: r.totalBiayaUtang, saldoAkhir: r.saldoAkhir },
      createdAt: now,
      updatedAt: now,
    };
    scenarios.push(saved);
    return HttpResponse.json(saved, { status: 201 });
  }),
  http.delete("*/api/scenarios/:id", ({ params }) => {
    const i = scenarios.findIndex((s) => s.id === params.id);
    if (i >= 0) scenarios.splice(i, 1);
    return new HttpResponse(null, { status: 204 });
  }),
];
