import { http, HttpResponse } from "msw";
import type { PlanCell, PlanCellStatus, PlanGrid, PlanSummaryRow } from "@/lib/api/plans";
import { JENIS_ORDER, type Jenis, type RencanaStatus } from "@/lib/api/types";
import { budgetMonthOf } from "@/lib/budget-month";
import { addMonths, todayJakarta } from "@/lib/month";
import { dailyLinkOf } from "./daily-reports";
import { firstNegative } from "./savings";
import { problem } from "./problem";
import { state } from "./state";
import type { MockCell } from "../fixtures-plans";

const INCOME: Jenis[] = ["pemasukan", "pemasukan_tambahan"];

function monthsBetween(from: string, to: string): string[] {
  const out: string[] = [];
  for (let m = from; m <= to && out.length < 36; m = addMonths(m, 1)) out.push(m);
  return out;
}

function toCell(c: MockCell | undefined): PlanCell | undefined {
  if (!c || c.manual + c.loan === 0) return undefined;
  return { nominal: c.manual + c.loan, manualNominal: c.manual, loanNominal: c.loan, loanIds: c.loanIds, locked: c.loanIds.length > 0 };
}

function find(platformId: string, bulan: string) {
  return state.planCells.find((c) => c.platformId === platformId && c.bulan === bulan);
}


const currentMonth = () => budgetMonthOf(todayJakarta(), state.settings.tanggalBatasGaji);
const planOf = (platformId: string, bulan: string) => {
  const c = find(platformId, bulan);
  return c ? c.manual + c.loan : 0;
};
const realisasiOf = (platformId: string, bulan: string) => state.transactions.filter((t) => t.platformId === platformId && t.bulanAnggaran === bulan).reduce((a, t) => a + t.nominal, 0);
const savingsPlanOf = (bulan: string) => state.savingsPlans.find((s) => s.bulan === bulan)?.nominal ?? 0;
const setorOf = (bulan: string) => state.savingsEntries.filter((s) => s.tipe === "setor" && s.bulanAnggaran === bulan).reduce((a, s) => a + s.nominal, 0);
const checkOf = (platformId: string | null, bulan: string) => state.planChecks.find((c) => c.platformId === platformId && c.bulan === bulan);

function cellStatus(rencana: number, realisasi: number, platformId: string | null, bulan: string, checkable: boolean): PlanCellStatus | undefined {
  const check = checkOf(platformId, bulan);
  if (rencana === 0 && realisasi === 0 && !check) return undefined;
  let status: RencanaStatus;
  if (check) status = "lunas";
  else if (rencana === 0) status = "tanpa_rencana";
  else if (realisasi === 0) status = "belum";
  else if (realisasi < rencana) status = "sebagian";
  else if (realisasi === rencana) status = "lunas";
  else status = "lebih";
  return {
    rencana,
    realisasi,
    sisa: status === "lunas" || status === "lebih" ? 0 : Math.max(0, rencana - realisasi),
    lebih: Math.max(0, realisasi - rencana),
    status,
    checked: !!check,
    ditandaiLunas: false,
    checkable: checkable && (!!check || rencana > 0),
    check: check ? { autoId: check.autoId, autoNominal: check.autoNominal } : null,
  };
}

// Mirrors PlanCheckDate.IsCheckWindowOpen without the payday rule: expenses any month, income only months that have started.
function checkWindowOpen(platformId: string, bulan: string) {
  const jenis = state.platforms.find((p) => p.id === platformId)?.jenis;
  return bulan <= currentMonth() || (!!jenis && !INCOME.includes(jenis));
}

function platformStatus(platformId: string, months: string[], isActive: boolean) {
  const out: Record<string, PlanCellStatus> = {};
  for (const m of months.filter((x) => checkWindowOpen(platformId, x))) {
    const s = cellStatus(planOf(platformId, m), realisasiOf(platformId, m), platformId, m, isActive && !dailyLinkOf(platformId));
    if (s) out[m] = s;
  }
  return out;
}

function checkTransactionDate(bulan: string) {
  return bulan >= currentMonth() ? todayJakarta() : `${bulan}-28`;
}

function buildGrid(from: string, to: string): PlanGrid {
  const months = monthsBetween(from, to);
  const groups = JENIS_ORDER.map((jenis) => ({
    jenis,
    platforms: state.platforms
      .filter((p) => p.jenis === jenis)
      .map((p) => {
        const cells: Record<string, PlanCell> = {};
        let total = 0;
        for (const m of months) {
          const cell = toCell(find(p.id, m));
          if (cell) {
            cells[m] = cell;
            total += cell.nominal;
          }
        }
        return { platformId: p.id, name: p.name, isActive: p.isActive, total, dailyLink: dailyLinkOf(p.id), cells, status: platformStatus(p.id, months, p.isActive) };
      })
      .filter((r) => r.isActive || r.total > 0),
  })).filter((g) => g.platforms.length > 0);

  const m0 = state.settings.bulanMulaiRencana;
  let saldo = state.settings.saldoAwal;
  let tabungan = 0;
  const summary: PlanSummaryRow[] = [];
  for (const m of months.filter((x) => x < m0)) {
    summary.push({ bulan: m, masuk: null, keluar: null, sisa: null, saldo: null, status: null, realisasiSisa: null, mutasiTabungan: null, tabungan: null, mutasiJoinPlan: null, joinPlan: null, totalAset: null, penyesuaian: null });
  }
  for (const m of monthsBetween(m0 < from ? m0 : from, to)) {
    let masuk = 0;
    let keluar = 0;
    for (const c of state.planCells.filter((x) => x.bulan === m)) {
      const jenis = state.platforms.find((p) => p.id === c.platformId)?.jenis;
      if (!jenis) continue;
      if (INCOME.includes(jenis)) masuk += c.manual + c.loan;
      else keluar += c.manual + c.loan;
    }
    const mutasi = savingsPlanOf(m);
    // Simplified: the API ties the balance to the projection; the mock only adds the recorded difference.
    const penyesuaian = state.balanceAdjustments.filter((a) => a.bulanAnggaran === m).reduce((a, b) => a + b.selisih, 0);
    saldo += masuk - keluar - mutasi + penyesuaian;
    tabungan += mutasi;
    let realisasiSisa: number | null = null;
    let selisih: { masuk: number; keluar: number; sisa: number } | null = null;
    if (m <= currentMonth()) {
      let rMasuk = 0;
      let rKeluar = 0;
      for (const t of state.transactions.filter((x) => x.bulanAnggaran === m)) {
        if (INCOME.includes(t.jenis)) rMasuk += t.nominal;
        else rKeluar += t.nominal;
      }
      realisasiSisa = rMasuk - rKeluar;
      selisih = { masuk: rMasuk - masuk, keluar: rKeluar - keluar, sisa: realisasiSisa - (masuk - keluar) };
    }
    if (m >= from && m >= m0) {
      summary.push({
        bulan: m, masuk, keluar, sisa: masuk - keluar, penyesuaian, saldo,
        tabunganAmanKumulatif: 0, expectedTabungan: 0, tabunganSesuaiTarget: 0, sisaCicilanKeDepan: 0,
        status: saldo < 0 ? "minus" : saldo < state.settings.bufferMinimum ? "di_bawah_buffer" : "aman",
        byJenis: { pemasukan: 0, pemasukan_tambahan: 0, biaya_tetap: 0, pengeluaran_rutin: 0, cicilan_utang: 0 },
        selisihRealisasiRencana: selisih,
        realisasiSisa, mutasiTabungan: mutasi, tabungan, mutasiJoinPlan: 0, joinPlan: 0, totalAset: saldo + tabungan,
      });
    }
  }
  const tabunganCells: Record<string, { nominal: number }> = {};
  const tabunganStatus: Record<string, PlanCellStatus> = {};
  let tabunganTotal = 0;
  for (const m of months) {
    const nominal = savingsPlanOf(m);
    if (nominal > 0) tabunganCells[m] = { nominal };
    tabunganTotal += nominal;
    const s = cellStatus(nominal, setorOf(m), null, m, true);
    if (s) tabunganStatus[m] = s;
  }
  return { months, groups, tabungan: { total: tabunganTotal, cells: tabunganCells, status: tabunganStatus }, summary };
}

export const plansHandlers = [
  http.get("*/api/plans/grid", ({ request }) => {
    const u = new URL(request.url);
    const from = u.searchParams.get("from") ?? currentMonth();
    const to = u.searchParams.get("to") ?? addMonths(from, 12);
    return HttpResponse.json(buildGrid(from, to));
  }),
  http.put("*/api/plans/cell", async ({ request }) => {
    const b = (await request.json()) as { platformId: string; bulan: string; nominal: number };
    const platform = state.platforms.find((p) => p.id === b.platformId);
    if (!platform) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
    if (!platform.isActive) return problem(422, "PLATFORM_ARCHIVED", "Platform diarsipkan.");
    const cell = find(b.platformId, b.bulan);
    if (cell && cell.loanIds.length > 0) return problem(409, "PLAN_LOCKED_BY_LOAN", "Sel dikunci pinjaman.", { months: [b.bulan] });
    if (cell) cell.manual = b.nominal;
    else state.planCells.push({ platformId: b.platformId, bulan: b.bulan, manual: b.nominal, loan: 0, loanIds: [] });
    return HttpResponse.json(toCell(find(b.platformId, b.bulan)) ?? { nominal: 0, manualNominal: 0, loanNominal: 0, loanIds: [], locked: false });
  }),
  http.post("*/api/plans/fill", async ({ request }) => {
    const b = (await request.json()) as { platformId: string; from: string; to: string; nominal: number; onlyEmpty: boolean };
    const months = monthsBetween(b.from, b.to);
    const locked = months.filter((m) => (find(b.platformId, m)?.loanIds.length ?? 0) > 0);
    if (locked.length > 0) return problem(409, "PLAN_LOCKED_BY_LOAN", "Ada bulan yang dikunci pinjaman.", { months: locked });
    let updated = 0;
    let skipped = 0;
    for (const m of months) {
      const cell = find(b.platformId, m);
      if (cell && cell.manual > 0 && b.onlyEmpty) {
        skipped += 1;
        continue;
      }
      if (cell) cell.manual = b.nominal;
      else state.planCells.push({ platformId: b.platformId, bulan: m, manual: b.nominal, loan: 0, loanIds: [] });
      updated += 1;
    }
    return HttpResponse.json({ updated, skipped });
  }),
  http.post("*/api/plans/checks", async ({ request }) => {
    const b = (await request.json()) as { platformId: string; bulan: string };
    const platform = state.platforms.find((p) => p.id === b.platformId);
    if (!platform) return problem(404, "NOT_FOUND", "Data tidak ditemukan.");
    if (dailyLinkOf(b.platformId)) return problem(409, "PLATFORM_DAILY_LINKED", "Baris Daily Budget tidak bisa dicentang. Catat lewat Daily Budget.");
    if (!platform.isActive) return problem(422, "PLATFORM_ARCHIVED", "Platform diarsipkan.");
    if (!checkWindowOpen(b.platformId, b.bulan)) return problem(422, "ADJUSTMENT_FUTURE_MONTH", "Bulan yang belum berjalan tidak bisa dicentang.");
    const rencana = planOf(b.platformId, b.bulan);
    if (rencana === 0) return problem(422, "NO_PLAN", "Tidak ada rencana di bulan ini.");
    if (checkOf(b.platformId, b.bulan)) return problem(409, "PLAN_ALREADY_CHECKED", "Rencana ini sudah dicentang.");
    const sisa = rencana - realisasiOf(b.platformId, b.bulan);
    let autoId: string | null = null;
    if (sisa > 0) {
      autoId = `t-auto-${state.transactions.length + 1}`;
      const tanggal = checkTransactionDate(b.bulan);
      state.transactions.push({ id: autoId, tanggal, bulanAnggaran: b.bulan, platformId: platform.id, platformName: platform.name, jenis: platform.jenis, nominal: sisa, keterangan: "Realisasi rencana", createdAt: `${tanggal}T09:00:00+07:00`, updatedAt: `${tanggal}T09:00:00+07:00` });
    }
    state.planChecks.push({ platformId: b.platformId, bulan: b.bulan, autoId, autoNominal: autoId ? sisa : null });
    return HttpResponse.json(cellStatus(rencana, realisasiOf(b.platformId, b.bulan), b.platformId, b.bulan, true), { status: 201 });
  }),
  http.delete("*/api/plans/checks", ({ request }) => {
    const u = new URL(request.url);
    const platformId = u.searchParams.get("platformId");
    const bulan = u.searchParams.get("bulan");
    if (!platformId || !bulan) return problem(400, "VALIDATION_FAILED", "Parameter tidak lengkap.");
    const i = state.planChecks.findIndex((c) => c.platformId === platformId && c.bulan === bulan);
    if (i < 0) return problem(404, "NOT_FOUND", "Data tidak ditemukan.");
    const [check] = state.planChecks.splice(i, 1);
    state.transactions = state.transactions.filter((t) => t.id !== check.autoId);
    return new HttpResponse(null, { status: 204 });
  }),
  http.put("*/api/savings/plan", async ({ request }) => {
    const b = (await request.json()) as { bulan: string; nominal: number };
    state.savingsPlans = state.savingsPlans.filter((s) => s.bulan !== b.bulan);
    if (b.nominal > 0) state.savingsPlans.push({ bulan: b.bulan, nominal: b.nominal });
    return HttpResponse.json({ bulan: b.bulan, nominal: b.nominal });
  }),
  http.post("*/api/savings/plan/fill", async ({ request }) => {
    const b = (await request.json()) as { from: string; to: string; nominal: number; onlyEmpty: boolean };
    let updated = 0;
    let skipped = 0;
    for (const m of monthsBetween(b.from, b.to)) {
      if (b.onlyEmpty && savingsPlanOf(m) > 0) {
        skipped += 1;
        continue;
      }
      state.savingsPlans = state.savingsPlans.filter((s) => s.bulan !== m);
      state.savingsPlans.push({ bulan: m, nominal: b.nominal });
      updated += 1;
    }
    return HttpResponse.json({ updated, skipped });
  }),
  http.post("*/api/savings/plan-checks", async ({ request }) => {
    const b = (await request.json()) as { bulan: string };
    const rencana = savingsPlanOf(b.bulan);
    if (rencana === 0) return problem(422, "NO_PLAN", "Tidak ada rencana di bulan ini.");
    if (checkOf(null, b.bulan)) return problem(409, "PLAN_ALREADY_CHECKED", "Rencana ini sudah dicentang.");
    const sisa = rencana - setorOf(b.bulan);
    let autoId: string | null = null;
    if (sisa > 0) {
      autoId = `s-auto-${state.savingsEntries.length + 1}`;
      const tanggal = checkTransactionDate(b.bulan);
      state.savingsEntries.push({ id: autoId, tanggal, bulanAnggaran: b.bulan, tipe: "setor", nominal: sisa, keterangan: "Setoran rencana", createdAt: `${tanggal}T09:00:00+07:00` });
    }
    state.planChecks.push({ platformId: null, bulan: b.bulan, autoId, autoNominal: autoId ? sisa : null });
    return HttpResponse.json(cellStatus(rencana, setorOf(b.bulan), null, b.bulan, true), { status: 201 });
  }),
  http.delete("*/api/savings/plan-checks", ({ request }) => {
    const bulan = new URL(request.url).searchParams.get("bulan");
    const i = state.planChecks.findIndex((c) => c.platformId === null && c.bulan === bulan);
    if (!bulan || i < 0) return problem(404, "NOT_FOUND", "Data tidak ditemukan.");
    const check = state.planChecks[i];
    const rest = state.savingsEntries.filter((s) => s.id !== check.autoId);
    const negative = firstNegative(rest);
    if (negative) return problem(409, "SAVINGS_BALANCE_NEGATIVE", `Tidak bisa dihapus: saldo tabungan akan minus pada ${negative}.`, { tanggal: negative });
    state.planChecks.splice(i, 1);
    state.savingsEntries = rest;
    return new HttpResponse(null, { status: 204 });
  }),
  http.post("*/api/plans/copy-month", async ({ request }) => {
    const b = (await request.json()) as { sourceMonth: string; targetMonth: string; overwrite: boolean };
    if (b.sourceMonth === b.targetMonth) return problem(400, "VALIDATION_FAILED", "Bulan sumber dan tujuan harus berbeda.");
    let copied = 0;
    let skipped = 0;
    for (const src of state.planCells.filter((c) => c.bulan === b.sourceMonth && c.manual > 0)) {
      const target = find(src.platformId, b.targetMonth);
      const archived = !state.platforms.find((p) => p.id === src.platformId)?.isActive;
      if (archived || (target && target.loanIds.length > 0) || (target && target.manual > 0 && !b.overwrite)) {
        skipped += 1;
        continue;
      }
      if (target) target.manual = src.manual;
      else state.planCells.push({ platformId: src.platformId, bulan: b.targetMonth, manual: src.manual, loan: 0, loanIds: [] });
      copied += 1;
    }
    return HttpResponse.json({ copied, skipped });
  }),
];
