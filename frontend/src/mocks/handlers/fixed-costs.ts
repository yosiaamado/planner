import { http, HttpResponse } from "msw";
import type { FixedCost, FixedCostInput, NewFixedCostInput } from "@/lib/api/fixed-costs";
import type { Platform } from "@/lib/api/platforms";
import { budgetMonthOf } from "@/lib/budget-month";
import { addMonths, todayJakarta } from "@/lib/month";
import { problem } from "./problem";
import { state } from "./state";

const current = () => budgetMonthOf(todayJakarta(), state.settings.tanggalBatasGaji);
const last = () => addMonths(state.settings.bulanMulaiRencana, 240);
const planned = (id: string, bulan: string) => state.planCells.find((c) => c.platformId === id && c.bulan === bulan)?.manual ?? 0;

function toDto(p: Platform): FixedCost {
  const now = planned(p.id, current());
  let since = addMonths(current(), 120);
  const later = planned(p.id, since);
  while (since > current() && planned(p.id, addMonths(since, -1)) === later) since = addMonths(since, -1);
  return { platformId: p.id, name: p.name, nominal: now, berikutnya: now === later ? null : { bulan: since, nominal: later }, tanggalJatuhTempo: p.tanggalJatuhTempo };
}

function fill(id: string, nominal: number, mulai: string) {
  state.planCells = state.planCells.filter((c) => c.platformId !== id || c.bulan < mulai);
  for (let m = mulai; m <= last(); m = addMonths(m, 1)) state.planCells.push({ platformId: id, bulan: m, manual: nominal, loan: 0, loanIds: [] });
}

const taken = (name: string, self?: string) => state.platforms.some((p) => p.id !== self && p.name.toLowerCase() === name.trim().toLowerCase());

export const fixedCostsHandlers = [
  http.get("*/api/fixed-costs", () =>
    HttpResponse.json({ bulanIni: current(), bulanTerakhir: last(), items: state.platforms.filter((p) => p.isActive && p.jenis === "biaya_tetap").map(toDto) }),
  ),
  http.post("*/api/fixed-costs", async ({ request }) => {
    const b = (await request.json()) as NewFixedCostInput & { nominal: number; mulai: string };
    if (taken(b.name)) return problem(409, "PLATFORM_NAME_TAKEN", "Nama sudah dipakai platform lain.");
    const created: Platform = {
      id: `p-${crypto.randomUUID().slice(0, 8)}`, name: b.name.trim(), jenis: "biaya_tetap", aliases: b.aliases ?? [], isActive: true, sortOrder: 99,
      warna: b.warna ?? null, catatan: b.catatan ?? null, hasData: true, recentUseCount: 0, tanggalJatuhTempo: b.tanggalJatuhTempo || null,
    };
    state.platforms.push(created);
    fill(created.id, b.nominal, b.mulai);
    return HttpResponse.json(toDto(created), { status: 201 });
  }),
  http.put("*/api/fixed-costs/:id", async ({ request, params }) => {
    const b = (await request.json()) as FixedCostInput;
    const p = state.platforms.find((x) => x.id === params.id && x.jenis === "biaya_tetap");
    if (!p) return problem(404, "NOT_FOUND", "Biaya tetap tidak ditemukan.");
    if (taken(b.name, p.id)) return problem(409, "PLATFORM_NAME_TAKEN", "Nama sudah dipakai platform lain.");
    p.name = b.name.trim();
    if (b.tanggalJatuhTempo !== undefined) p.tanggalJatuhTempo = b.tanggalJatuhTempo || null;
    if (b.nominal !== undefined && b.mulai) fill(p.id, b.nominal, b.mulai);
    return HttpResponse.json(toDto(p));
  }),
];
