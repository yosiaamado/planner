import { http, HttpResponse } from "msw";
import type { PlanCell, PlanGrid, PlanSummaryRow } from "@/lib/api/plans";
import { JENIS_ORDER, type Jenis } from "@/lib/api/types";
import { addMonths, todayJakarta } from "@/lib/month";
import { dailyLinkOf } from "./daily-reports";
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
        return { platformId: p.id, name: p.name, isActive: p.isActive, total, dailyLink: dailyLinkOf(p.id), cells };
      })
      .filter((r) => r.isActive || r.total > 0),
  })).filter((g) => g.platforms.length > 0);

  const m0 = state.settings.bulanMulaiRencana;
  let saldo = state.settings.saldoAwal;
  const summary: PlanSummaryRow[] = [];
  for (const m of months.filter((x) => x < m0)) {
    summary.push({ bulan: m, masuk: null, keluar: null, sisa: null, saldo: null, status: null });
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
    saldo += masuk - keluar;
    if (m >= from && m >= m0) {
      summary.push({
        bulan: m, masuk, keluar, sisa: masuk - keluar, saldo,
        tabunganAmanKumulatif: 0, expectedTabungan: 0, tabunganSesuaiTarget: 0, sisaCicilanKeDepan: 0,
        status: saldo < 0 ? "minus" : saldo < state.settings.bufferMinimum ? "di_bawah_buffer" : "aman",
        byJenis: { pemasukan: 0, pemasukan_tambahan: 0, pengeluaran_rutin: 0, cicilan_utang: 0 },
        selisihRealisasiRencana: null,
      });
    }
  }
  return { months, groups, summary };
}

export const plansHandlers = [
  http.get("*/api/plans/grid", ({ request }) => {
    const u = new URL(request.url);
    const from = u.searchParams.get("from") ?? todayJakarta().slice(0, 7);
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
