import { http, HttpResponse } from "msw";
import type { BalanceAdjustment, BalanceAdjustmentInput } from "@/lib/api/balance-adjustments";
import { addMonths } from "@/lib/month";
import { problem } from "./problem";
import { state } from "./state";

const BASE_TERCATAT = 11_800_000;

function budgetMonth(tanggal: string, batas = state.settings.tanggalBatasGaji) {
  const month = tanggal.slice(0, 7);
  return Number(tanggal.slice(8, 10)) >= batas ? addMonths(month, 1) : month;
}

function latest() {
  return state.balanceAdjustments.reduce<string | null>((max, a) => (max === null || a.tanggal > max ? a.tanggal : max), null);
}

function tercatatAt(tanggal: string) {
  return BASE_TERCATAT + state.balanceAdjustments.filter((a) => a.tanggal <= tanggal).reduce((sum, a) => sum + a.selisih, 0);
}

function checkDate(tanggal: string | null): Response | null {
  if (!tanggal || !/^\d{4}-\d{2}-\d{2}$/.test(tanggal)) {
    return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: { tanggal: ["Tanggal wajib diisi."] } });
  }
  const awal = state.settings.tanggalSaldoAwal;
  if (tanggal <= awal) {
    return problem(422, "BALANCE_ADJUSTMENT_BEFORE_START", "Tanggal harus setelah tanggal saldo awal.", { tanggalSaldoAwal: awal });
  }
  const last = latest();
  if (last && tanggal < last) {
    return problem(409, "BALANCE_ADJUSTMENT_OUT_OF_ORDER", `Hapus penyesuaian tanggal ${last} dulu untuk menyesuaikan tanggal sebelumnya.`, { tanggalTerakhir: last });
  }
  return null;
}

function syncDashboard(delta: number) {
  state.dashboard.saldoSekarang += delta;
  state.dashboard.penyesuaianTerakhir = latest();
}

export const balanceAdjustmentsHandlers = [
  http.get("*/api/balance-adjustments/preview", ({ request }) => {
    const q = new URL(request.url).searchParams;
    const tanggal = q.get("tanggal");
    const bad = checkDate(tanggal);
    if (bad) return bad;
    if (!tanggal) return problem(400, "VALIDATION_FAILED", "Tanggal wajib diisi.");
    const raw = q.get("saldoNyata");
    const saldoTercatat = tercatatAt(tanggal);
    const saldoNyata = raw === null ? null : Number(raw);
    return HttpResponse.json({
      tanggal,
      bulanAnggaran: budgetMonth(tanggal),
      saldoTercatat,
      saldoNyata,
      selisih: saldoNyata === null ? null : saldoNyata - saldoTercatat,
      tanggalTerakhir: latest(),
    });
  }),
  http.get("*/api/balance-adjustments", () =>
    HttpResponse.json([...state.balanceAdjustments].sort((a, b) => b.tanggal.localeCompare(a.tanggal) || b.createdAt.localeCompare(a.createdAt))),
  ),
  http.post("*/api/balance-adjustments", async ({ request }) => {
    const body = (await request.json()) as BalanceAdjustmentInput;
    const bad = checkDate(body.tanggal ?? null);
    if (bad) return bad;
    if (!Number.isInteger(body.saldoNyata)) {
      return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: { saldoNyata: ["Saldo nyata wajib diisi."] } });
    }
    const saldoTercatat = tercatatAt(body.tanggal);
    const created: BalanceAdjustment = {
      id: `ba-${state.balanceAdjustments.length + 1}`,
      tanggal: body.tanggal,
      bulanAnggaran: budgetMonth(body.tanggal),
      saldoNyata: body.saldoNyata,
      saldoTercatat,
      selisih: body.saldoNyata - saldoTercatat,
      catatan: body.catatan?.trim() || null,
      createdAt: new Date().toISOString(),
      tercatatSaatIni: saldoTercatat,
      perluDitinjau: false,
    };
    state.balanceAdjustments.push(created);
    syncDashboard(created.selisih);
    return HttpResponse.json(created, { status: 201, headers: { Location: `/api/balance-adjustments/${created.id}` } });
  }),
  http.delete("*/api/balance-adjustments/:id", ({ params }) => {
    const removed = state.balanceAdjustments.find((a) => a.id === params.id);
    if (!removed) return problem(404, "NOT_FOUND", "Penyesuaian tidak ditemukan.");
    state.balanceAdjustments = state.balanceAdjustments.filter((a) => a.id !== params.id);
    syncDashboard(-removed.selisih);
    return new HttpResponse(null, { status: 204 });
  }),
];
