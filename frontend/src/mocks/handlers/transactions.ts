import { http, HttpResponse } from "msw";
import type { Transaction, TransactionInput } from "@/lib/api/transactions";
import { platforms } from "../fixtures";
import { problem } from "./problem";
import { state } from "./state";

function build(body: TransactionInput, id: string): Transaction | Response {
  const platform = state.platforms.find((p) => p.id === body.platformId) ?? platforms.find((p) => p.id === body.platformId);
  if (!platform) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
  if (!Number.isInteger(body.nominal) || body.nominal < 1) {
    return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: { nominal: ["Nominal harus lebih dari 0."] } });
  }
  const now = new Date().toISOString();
  return {
    id,
    tanggal: body.tanggal,
    bulanAnggaran: body.bulanAnggaran ?? body.tanggal.slice(0, 7),
    platformId: platform.id,
    platformName: platform.name,
    jenis: platform.jenis,
    nominal: body.nominal,
    keterangan: body.keterangan ?? null,
    createdAt: now,
    updatedAt: now,
  };
}

function applyToDashboard(tx: Transaction) {
  const d = state.dashboard;
  const sign = tx.jenis === "pemasukan" || tx.jenis === "pemasukan_tambahan" ? 1 : -1;
  d.saldoSekarang += sign * tx.nominal;
  let bill = d.tagihanBelumLunas.find((b) => b.platformId === tx.platformId) ?? null;
  if (bill) {
    const realisasi = bill.realisasi + tx.nominal;
    const sisa = Math.max(0, bill.rencana - realisasi);
    bill = { ...bill, realisasi, sisa, lebih: Math.max(0, realisasi - bill.rencana), status: sisa === 0 ? (realisasi > bill.rencana ? "lebih_bayar" : "lunas") : "sebagian" };
    if (sisa === 0) {
      d.tagihanBelumLunas = d.tagihanBelumLunas.filter((b) => b.platformId !== tx.platformId);
      d.tagihan.lunas += 1;
    } else {
      const next = bill;
      d.tagihanBelumLunas = d.tagihanBelumLunas.map((b) => (b.platformId === tx.platformId ? next : b));
    }
  }
  return bill;
}

export const transactionsHandlers = [
  http.get("*/api/transactions", ({ request }) => {
    const q = new URL(request.url).searchParams;
    const page = Number(q.get("page") ?? 1);
    const pageSize = Number(q.get("pageSize") ?? 50);
    const text = q.get("q")?.toLowerCase();
    const items = state.transactions
      .filter((t) => (!q.get("bulan") || t.bulanAnggaran === q.get("bulan")) && (!q.get("platformId") || t.platformId === q.get("platformId")) && (!q.get("jenis") || t.jenis === q.get("jenis")) && (!text || (t.keterangan ?? "").toLowerCase().includes(text)))
      .sort((a, b) => b.tanggal.localeCompare(a.tanggal) || b.createdAt.localeCompare(a.createdAt));
    return HttpResponse.json({ items: items.slice((page - 1) * pageSize, page * pageSize), page, pageSize, total: items.length });
  }),
  http.post("*/api/transactions", async ({ request }) => {
    const tx = build((await request.json()) as TransactionInput, `t-${state.transactions.length + 100}`);
    if (tx instanceof Response) return tx;
    state.transactions.push(tx);
    return HttpResponse.json({ transaction: tx, bill: applyToDashboard(tx) }, { status: 201 });
  }),
  http.put("*/api/transactions/:id", async ({ request, params }) => {
    const index = state.transactions.findIndex((t) => t.id === params.id);
    if (index < 0) return problem(404, "NOT_FOUND", "Transaksi tidak ditemukan.");
    const tx = build((await request.json()) as TransactionInput, String(params.id));
    if (tx instanceof Response) return tx;
    state.transactions[index] = tx;
    return HttpResponse.json({ transaction: tx, bill: null });
  }),
  http.delete("*/api/transactions/:id", ({ params }) => {
    const before = state.transactions.length;
    state.transactions = state.transactions.filter((t) => t.id !== params.id);
    if (state.transactions.length === before) return problem(404, "NOT_FOUND", "Transaksi tidak ditemukan.");
    return new HttpResponse(null, { status: 204 });
  }),
];
