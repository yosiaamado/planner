import { http, HttpResponse } from "msw";
import type { BillItem } from "@/lib/api/bills";
import { problem } from "./problem";
import { state } from "./state";

export const billsHandlers = [
  http.get("*/api/bills", ({ request }) => {
    const bulan = new URL(request.url).searchParams.get("bulan") ?? state.dashboard.currentMonth;
    const items = [...state.dashboard.tagihanBelumLunas, ...state.paidBills].filter((b) => b.bulan === bulan);
    const paidCount = items.filter((b) => b.status === "lunas" || b.status === "lebih_bayar").length;
    return HttpResponse.json({
      bulan,
      items,
      summary: { totalBills: items.length, paidCount, monthStatus: paidCount === items.length ? "lunas" : "belum_lunas" },
    });
  }),
  http.post("*/api/bills/mark-paid", async ({ request }) => {
    const b = (await request.json()) as { platformId: string; bulan: string; catatan?: string };
    const d = state.dashboard;
    if (!state.platforms.some((p) => p.id === b.platformId)) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
    if (b.bulan > d.currentMonth) return problem(422, "ADJUSTMENT_FUTURE_MONTH", "Tidak bisa menandai lunas untuk bulan setelah bulan ini.");
    if (state.paidBills.some((x) => x.platformId === b.platformId && x.bulan === b.bulan && x.manualLunas)) {
      return problem(409, "ADJUSTMENT_EXISTS", "Tagihan ini sudah ditandai lunas.");
    }
    const open = d.tagihanBelumLunas.find((x) => x.platformId === b.platformId && x.bulan === b.bulan);
    if (!open) return problem(422, "NO_BILL", "Tidak ada rencana untuk platform dan bulan ini.");
    const paid: BillItem = {
      ...open,
      status: "lunas",
      sisa: 0,
      manualLunas: { id: `adj-${state.paidBills.length + 1}`, catatan: b.catatan ?? null, createdAt: new Date().toISOString() },
    };
    d.tagihanBelumLunas = d.tagihanBelumLunas.filter((x) => x !== open);
    d.tagihan.lunas += 1;
    state.paidBills.push(paid);
    return HttpResponse.json(paid, { status: 201 });
  }),
  http.delete("*/api/bills/mark-paid/:id", ({ params }) => {
    const paid = state.paidBills.find((x) => x.manualLunas?.id === params.id);
    if (!paid) return problem(404, "NOT_FOUND", "Tanda lunas tidak ditemukan.");
    state.paidBills = state.paidBills.filter((x) => x !== paid);
    state.dashboard.tagihanBelumLunas.push({ ...paid, status: paid.realisasi > 0 ? "sebagian" : "belum_bayar", sisa: Math.max(0, paid.rencana - paid.realisasi), manualLunas: null });
    state.dashboard.tagihan.lunas -= 1;
    return new HttpResponse(null, { status: 204 });
  }),
];
