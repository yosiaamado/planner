import { http, HttpResponse } from "msw";
import type { DailyKind, DailyLinks, PlatformMonth, PutLinksBody } from "@/lib/api/daily-reports";
import { platforms } from "../fixtures";
import { problem } from "./problem";

const DEFAULT_LINKS = { expense: "p-hidup", income: "p-thr" };
const linkState = { ...DEFAULT_LINKS };

export function resetDailyReportsMock() {
  Object.assign(linkState, DEFAULT_LINKS);
}

export function dailyLinkOf(platformId: string): DailyKind | null {
  return linkState.expense === platformId ? "expense" : linkState.income === platformId ? "income" : null;
}

function ref(id: string) {
  const p = platforms.find((x) => x.id === id);
  return p ? { platformId: p.id, name: p.name, jenis: p.jenis, persisted: true } : null;
}

function links(): DailyLinks {
  return { expense: ref(linkState.expense), income: ref(linkState.income) };
}

const ENTRY_BASE = { kind: "expense" as const, bulan: "2026-12", platformId: "p-hidup" };

export function platformMonth(platformId: string, bulan: string): PlatformMonth {
  const name = platforms.find((p) => p.id === platformId)?.name ?? "";
  const kind: DailyKind = dailyLinkOf(platformId) ?? "expense";
  if (bulan !== "2026-12") {
    return { platformId, platformName: name, kind, bulan, rencana: 0, realisasi: 0, dailyTotal: 0, otherTotal: 0, truncated: false, days: [], categories: [] };
  }
  return {
    platformId,
    platformName: name,
    kind,
    bulan,
    rencana: 3000000,
    realisasi: 945000,
    dailyTotal: 945000,
    otherTotal: 0,
    truncated: false,
    days: [
      {
        tanggal: "2026-12-10",
        total: 145000,
        entries: [
          { ...ENTRY_BASE, id: "e-3", tanggal: "2026-12-10", nominal: 100000, catatan: "Makan malam", categoryId: "c-makan", categoryName: "Makan", categoryIcon: "utensils", categoryWarna: "#F97316" },
          { ...ENTRY_BASE, id: "e-2", tanggal: "2026-12-10", nominal: 45000, catatan: null, categoryId: "c-transport", categoryName: "Transport", categoryIcon: "bus", categoryWarna: "#0EA5E9" },
        ],
      },
      {
        tanggal: "2026-12-03",
        total: 800000,
        entries: [
          { ...ENTRY_BASE, id: "e-1", tanggal: "2026-12-03", nominal: 800000, catatan: "Belanja bulanan", categoryId: "c-belanja", categoryName: "Belanja", categoryIcon: "shopping-bag", categoryWarna: "#A855F7" },
        ],
      },
    ],
    categories: [
      { categoryId: "c-belanja", name: "Belanja", icon: "shopping-bag", warna: "#A855F7", total: 800000, count: 1 },
      { categoryId: "c-makan", name: "Makan", icon: "utensils", warna: "#F97316", total: 100000, count: 1 },
      { categoryId: "c-transport", name: "Transport", icon: "bus", warna: "#0EA5E9", total: 45000, count: 1 },
    ],
  };
}

export const dailyReportsHandlers = [
  http.get("*/api/daily/platform-month", ({ request }) => {
    const u = new URL(request.url);
    const platformId = u.searchParams.get("platformId") ?? "";
    const bulan = u.searchParams.get("bulan") ?? "";
    if (!platforms.some((p) => p.id === platformId)) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
    if (!dailyLinkOf(platformId)) return problem(422, "PLATFORM_NOT_DAILY_LINKED", "Platform ini tidak tertaut ke Daily Budget.");
    return HttpResponse.json(platformMonth(platformId, bulan));
  }),
  http.get("*/api/daily/links", () => HttpResponse.json(links())),
  http.put("*/api/daily/links", async ({ request }) => {
    const b = (await request.json()) as PutLinksBody;
    const expense = platforms.find((p) => p.id === b.expensePlatformId);
    const income = platforms.find((p) => p.id === b.incomePlatformId);
    if (!expense || !income) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
    if (expense.jenis !== "pengeluaran_rutin" || (income.jenis !== "pemasukan" && income.jenis !== "pemasukan_tambahan")) {
      return problem(422, "PLATFORM_JENIS_MISMATCH", "Jenis platform tidak sesuai.");
    }
    if (!expense.isActive || !income.isActive) return problem(422, "PLATFORM_ARCHIVED", "Platform diarsipkan.");
    const moved = {
      expense: linkState.expense === b.expensePlatformId ? 0 : 12,
      income: linkState.income === b.incomePlatformId ? 0 : 2,
    };
    linkState.expense = b.expensePlatformId;
    linkState.income = b.incomePlatformId;
    return HttpResponse.json({ links: links(), movedEntries: moved });
  }),
];
