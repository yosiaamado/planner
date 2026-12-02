import { http, HttpResponse } from "msw";
import type { SavingsEntry, SavingsEntryInput } from "@/lib/api/savings";
import { formatRupiah } from "@/lib/format";
import { todayJakarta } from "@/lib/month";
import { problem } from "./problem";
import { state, type MockSavingsEntry } from "./state";

const byPosition = (a: MockSavingsEntry, b: MockSavingsEntry) => a.tanggal.localeCompare(b.tanggal) || a.createdAt.localeCompare(b.createdAt) || a.id.localeCompare(b.id);
const signed = (e: MockSavingsEntry) => (e.tipe === "setor" ? e.nominal : -e.nominal);

export function ledger() {
  const asc = [...state.savingsEntries].sort(byPosition);
  let running = state.settings.saldoAwalTabungan;
  const planned = new Set(state.planChecks.map((c) => c.autoId).filter(Boolean));
  const entries: SavingsEntry[] = asc.map((e) => {
    running += signed(e);
    return { ...e, saldoSetelah: running, dariRencana: planned.has(e.id) };
  });
  return { saldoAwal: state.settings.saldoAwalTabungan, saldo: running, entries: entries.reverse() };
}

export function firstNegative(entries: MockSavingsEntry[]): string | null {
  let running = state.settings.saldoAwalTabungan;
  for (const e of [...entries].sort(byPosition)) {
    running += signed(e);
    if (running < 0) return e.tanggal;
  }
  return null;
}

export const savingsHandlers = [
  http.get("*/api/savings", () => HttpResponse.json(ledger())),
  http.post("*/api/savings/entries", async ({ request }) => {
    const b = (await request.json()) as SavingsEntryInput;
    const fields: Record<string, string[]> = {};
    if (!b.tanggal) fields.tanggal = ["Tanggal wajib diisi."];
    else if (b.tanggal > todayJakarta()) fields.tanggal = ["Tanggal tidak boleh di masa depan."];
    if (!Number.isInteger(b.nominal) || b.nominal < 1) fields.nominal = ["Nominal harus antara 1 dan 1.000.000.000.000."];
    if (Object.keys(fields).length > 0) return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: fields });
    const created: MockSavingsEntry = {
      id: `sv-${state.savingsEntries.length + 1}`,
      tanggal: b.tanggal,
      bulanAnggaran: b.bulanAnggaran ?? b.tanggal.slice(0, 7),
      tipe: b.tipe,
      nominal: b.nominal,
      keterangan: b.keterangan ?? null,
      createdAt: new Date().toISOString(),
    };
    if (b.tipe === "tarik") {
      // Max withdrawal = lowest running balance from the new entry's position onward.
      const after = [...state.savingsEntries, created].sort(byPosition);
      const from = after.indexOf(created);
      let running = state.settings.saldoAwalTabungan;
      let lowest = Infinity;
      after.forEach((e, i) => {
        if (e !== created) running += signed(e);
        if (i >= from) lowest = Math.min(lowest, running);
      });
      if (b.nominal > lowest) {
        return problem(422, "SAVINGS_INSUFFICIENT", `Saldo tabungan tidak cukup. Maksimal penarikan pada tanggal ini ${formatRupiah(Math.max(0, lowest))}.`, { saldoTersedia: Math.max(0, lowest) });
      }
    }
    state.savingsEntries.push(created);
    const view = ledger().entries.find((e) => e.id === created.id);
    return HttpResponse.json(view, { status: 201 });
  }),
  http.delete("*/api/savings/entries/:id", ({ params }) => {
    const id = String(params.id);
    if (!state.savingsEntries.some((e) => e.id === id)) return problem(404, "NOT_FOUND", "Data tidak ditemukan.");
    const rest = state.savingsEntries.filter((e) => e.id !== id);
    const negative = firstNegative(rest);
    if (negative) return problem(409, "SAVINGS_BALANCE_NEGATIVE", `Tidak bisa dihapus: saldo tabungan akan minus pada ${negative}.`, { tanggal: negative });
    state.savingsEntries = rest;
    state.planChecks = state.planChecks.filter((c) => c.autoId !== id);
    return new HttpResponse(null, { status: 204 });
  }),
];
