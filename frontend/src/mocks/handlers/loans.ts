import { http, HttpResponse } from "msw";
import type { LoanInput } from "@/lib/api/loans";
import type { LoanStatus } from "@/lib/api/types";
import { toLoan, type StoredLoan } from "../fixtures-loans";
import { problem } from "./problem";
import { state } from "./state";

const TRANSITIONS: Record<string, LoanStatus[]> = {
  rencana: ["aktif", "batal"],
  aktif: ["rencana", "batal"],
  batal: ["rencana"],
  lunas: [],
};

function checkPlatforms(input: LoanInput) {
  const cair = state.platforms.find((p) => p.id === input.platformCairId);
  const cicilan = state.platforms.find((p) => p.id === input.platformCicilanId);
  if (!cair || !cicilan) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
  if (!cair.isActive || !cicilan.isActive) return problem(422, "PLATFORM_ARCHIVED", "Platform diarsipkan.");
  if (cair.jenis !== "pemasukan_tambahan" || cicilan.jenis !== "cicilan_utang") {
    return problem(422, "PLATFORM_JENIS_MISMATCH", "Jenis platform tidak sesuai untuk pinjaman.");
  }
  if (input.tanggalJatuhTempo !== undefined) cicilan.tanggalJatuhTempo = input.tanggalJatuhTempo || null;
  return null;
}

function fromInput(input: LoanInput, id: string, status: LoanStatus): StoredLoan {
  const base = { id, nama: input.nama, status, cair: input.cair, bulanCair: input.bulanCair, platformCairId: input.platformCairId, platformCicilanId: input.platformCicilanId, catatan: input.catatan ?? null };
  return input.tipe === "institusi"
    ? { ...base, tipe: "institusi", pokok: input.pokok, cicilan: input.cicilan, tenorBulan: input.tenorBulan, bulanCicilanPertama: input.bulanCicilanPertama, totalKembali: null, jadwalKembali: null }
    : { ...base, tipe: "pribadi", pokok: null, cicilan: null, tenorBulan: null, bulanCicilanPertama: null, totalKembali: input.totalKembali, jadwalKembali: input.jadwalKembali };
}

export const loansHandlers = [
  http.get("*/api/loans", () => {
    const items = state.loans.map(toLoan);
    const biayaUtangAktif = items.filter((l) => l.status === "aktif" || l.status === "lunas").reduce((a, l) => a + l.metrics.biayaPinjaman, 0);
    return HttpResponse.json({ items, totals: { biayaUtangAktif } });
  }),
  http.get("*/api/loans/:id", ({ params }) => {
    const loan = state.loans.find((l) => l.id === params.id);
    return loan ? HttpResponse.json(toLoan(loan)) : problem(404, "NOT_FOUND", "Pinjaman tidak ditemukan.");
  }),
  http.post("*/api/loans", async ({ request }) => {
    const input = (await request.json()) as LoanInput;
    const bad = checkPlatforms(input);
    if (bad) return bad;
    const stored = fromInput(input, `l-${state.loans.length + 1}`, input.status ?? "rencana");
    state.loans.push(stored);
    return HttpResponse.json(toLoan(stored), { status: 201 });
  }),
  http.put("*/api/loans/:id", async ({ request, params }) => {
    const index = state.loans.findIndex((l) => l.id === params.id);
    if (index < 0) return problem(404, "NOT_FOUND", "Pinjaman tidak ditemukan.");
    const input = (await request.json()) as LoanInput;
    const bad = checkPlatforms(input);
    if (bad) return bad;
    state.loans[index] = fromInput(input, String(params.id), state.loans[index].status);
    return HttpResponse.json(toLoan(state.loans[index]));
  }),
  http.post("*/api/loans/:id/status", async ({ request, params }) => {
    const loan = state.loans.find((l) => l.id === params.id);
    if (!loan) return problem(404, "NOT_FOUND", "Pinjaman tidak ditemukan.");
    const { status } = (await request.json()) as { status: LoanStatus };
    if (!TRANSITIONS[loan.status].includes(status)) {
      return problem(409, "LOAN_STATUS_TRANSITION", "Perubahan status tidak diizinkan.", { from: loan.status, to: status });
    }
    loan.status = status;
    return HttpResponse.json(toLoan(loan));
  }),
  http.delete("*/api/loans/:id", ({ params }) => {
    const before = state.loans.length;
    state.loans = state.loans.filter((l) => l.id !== params.id);
    return state.loans.length === before ? problem(404, "NOT_FOUND", "Pinjaman tidak ditemukan.") : new HttpResponse(null, { status: 204 });
  }),
];
