import { http, HttpResponse } from "msw";
import type { MonthRow, PlatformSummary, SummaryResponse } from "@/lib/api/summary";
import type { Mode, Month, MonthStatus } from "@/lib/api/types";
import { addMonths } from "@/lib/month";
import { platforms, settings } from "../fixtures";
import { dailyLinkOf } from "./daily-reports";
import { state } from "./state";

export const CURRENT_MONTH: Month = "2026-12";
const START: Month = "2026-12";

// Fictional figures: the mock only has to be self-consistent, not engine-exact.
const SISA = [6440000, -10020000, 6100000, 310000, 375000, 375000, 3250000, 3250000, 3250000, 3250000, 3250000, 3250000, 3250000];
const MASUK = [15000000, 9000000, 14000000, 9000000, 9000000, 9000000, 9000000, 9000000, 9000000, 9000000, 9000000, 9000000, 9000000];
const SISA_CICILAN = [48250000, 41500000, 36000000, 31000000, 26000000, 21000000, 16000000, 12000000, 8000000, 4000000, 2000000, 1000000, 0];

export function statusOf(saldo: number, buffer: number): MonthStatus {
  return saldo < 0 ? "minus" : saldo < buffer ? "di_bawah_buffer" : "aman";
}

export function baselineMonths(): { bulan: Month; masuk: number; keluar: number; saldo: number }[] {
  let saldo = settings.saldoAwal;
  return SISA.map((sisa, i) => {
    saldo += sisa;
    return { bulan: addMonths(START, i), masuk: MASUK[i], keluar: MASUK[i] - sisa, saldo };
  });
}

export function buildRows(mode: Mode): MonthRow[] {
  const base = baselineMonths();
  const realisasi = mode === "realisasi";
  const saldoAwalTabungan = state.settings.saldoAwalTabungan;
  const planOf = (m: Month) => state.savingsPlans.find((p) => p.bulan === m)?.nominal ?? 0;
  const net = (m: Month, tipe: "setor" | "tarik") => state.savingsEntries.filter((e) => e.tipe === tipe && e.bulanAnggaran === m).reduce((a, e) => a + e.nominal, 0);
  const mutasi = base.map((b) => {
    const actual = net(b.bulan, "setor") - net(b.bulan, "tarik");
    if (mode === "rencana") return planOf(b.bulan);
    if (mode === "realisasi") return actual;
    if (b.bulan < CURRENT_MONTH) return actual;
    return b.bulan === CURRENT_MONTH ? Math.max(net(b.bulan, "setor"), planOf(b.bulan)) - net(b.bulan, "tarik") : planOf(b.bulan);
  });
  const cumulative = mutasi.map((_, i) => mutasi.slice(0, i + 1).reduce((a, n) => a + n, 0));
  const withoutSavings = realisasi ? base.map(() => settings.saldoAwal) : base.map((b) => b.saldo);
  const saldos = withoutSavings.map((s, i) => s - cumulative[i]);
  const aman: number[] = new Array(base.length);
  let suffix = Infinity;
  for (let i = base.length - 1; i >= 0; i--) {
    suffix = Math.min(suffix, saldos[i]);
    aman[i] = Math.max(0, suffix);
  }
  return base.map((b, i) => {
    const masuk = realisasi ? 0 : b.masuk;
    const keluar = realisasi ? 0 : b.keluar;
    const tambahan = i === 0 ? masuk : Math.max(0, masuk - 9000000);
    const rutin = i === 0 ? 5000000 : i === 1 ? 11000000 : Math.min(keluar, 5000000);
    return {
      bulan: b.bulan,
      masuk,
      keluar,
      sisa: masuk - keluar,
      penyesuaian: 0,
      saldo: saldos[i],
      tabunganAmanKumulatif: aman[i],
      expectedTabungan: i === 0 ? aman[0] : aman[i] - aman[i - 1],
      tabunganSesuaiTarget: Math.min(i === 0 ? aman[0] : aman[i] - aman[i - 1], settings.targetTabunganPerBulan),
      sisaCicilanKeDepan: SISA_CICILAN[i],
      status: statusOf(saldos[i], settings.bufferMinimum),
      byJenis: {
        pemasukan: masuk - tambahan,
        pemasukan_tambahan: tambahan,
        biaya_tetap: 0,
        pengeluaran_rutin: rutin > keluar ? keluar : rutin,
        cicilan_utang: Math.max(0, keluar - rutin),
      },
      mutasiTabungan: mutasi[i],
      tabungan: saldoAwalTabungan + cumulative[i],
      mutasiJoinPlan: 0,
      joinPlan: 0,
      totalAset: withoutSavings[i] + saldoAwalTabungan,
      selisihRealisasiRencana: i === 0 ? { masuk: -b.masuk, keluar: -b.keluar, sisa: -SISA[0] } : null,
    };
  });
}

const PLATFORM_PLAN: Record<string, Record<Month, number>> = {
  "p-gaji": { "2027-01": 9000000, "2027-02": 9000000, "2027-03": 9000000 },
  "p-thr": { "2027-02": 5000000 },
  "p-cair": { "2026-12": 15000000 },
  "p-kos": { "2026-12": 2000000, "2027-01": 2000000, "2027-02": 2000000, "2027-03": 2000000 },
  "p-hidup": { "2026-12": 3000000, "2027-01": 9000000, "2027-02": 3000000, "2027-03": 3000000 },
  "p-paylater-a": { "2026-12": 2650000, "2027-01": 2650000, "2027-02": 2650000 },
  "p-paylater-b": { "2026-12": 1730000, "2027-01": 1730000 },
  "p-paylater-c": { "2026-12": 1000000, "2027-01": 1000000, "2027-02": 1000000 },
  "p-pinjol-d": { "2026-12": 425000 },
  "p-paylater-e": { "2026-12": 400000 },
  "p-paylater-f": { "2026-12": 300000 },
};

function buildPlatforms(): PlatformSummary[] {
  return platforms.map((p) => ({
    platformId: p.id,
    name: p.name,
    jenis: p.jenis,
    isActive: p.isActive,
    dailyLink: dailyLinkOf(p.id),
    months: Object.fromEntries(
      Object.entries(PLATFORM_PLAN[p.id] ?? {}).map(([bulan, rencana]) => [bulan, { rencana, realisasi: 0, selisih: -rencana }]),
    ),
  }));
}

export const summaryHandlers = [
  http.get("*/api/summary/platforms", () => HttpResponse.json(buildPlatforms())),
  http.get("*/api/summary", ({ request }) => {
    const url = new URL(request.url);
    const mode = (url.searchParams.get("mode") as Mode | null) ?? "proyeksi";
    const from = url.searchParams.get("from");
    const to = url.searchParams.get("to");
    const rows = buildRows(mode).filter((r) => (!from || r.bulan >= from) && (!to || r.bulan <= to));
    const body: SummaryResponse = {
      mode,
      currentMonth: CURRENT_MONTH,
      rangeStart: rows[0]?.bulan ?? START,
      rangeEnd: rows.at(-1)?.bulan ?? START,
      bufferMinimum: settings.bufferMinimum,
      rows,
    };
    return HttpResponse.json(body);
  }),
];
