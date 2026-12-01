import { screen } from "@testing-library/react";
import { http, HttpResponse } from "msw";
import { describe, expect, it, vi } from "vitest";
import type { DailyOverview } from "@/lib/api/daily";
import { dailyLinks } from "@/mocks/fixtures-daily";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { RingkasanView } from "./ringkasan-view";

vi.mock("recharts", () => import("@/test/recharts-stub"));
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  usePathname: () => "/daily/ringkasan",
  useSearchParams: () => new URLSearchParams("bulan=2026-12"),
}));

const perDay = Array.from({ length: 31 }, (_, i) => ({ tanggal: `2026-12-${String(i + 1).padStart(2, "0")}`, expense: i === 0 ? 100000 : 0, income: 0 }));
const base: DailyOverview = {
  bulan: "2026-12", today: "2026-12-10", daysInMonth: 31, remainingDays: 22, links: dailyLinks, budget: 0, spent: 100000, spentToday: 0,
  sisaBulanIni: -100000, sisaPerHari: null, jatahHariIni: null, sisaHariIni: null, overBudget: true, income: { rencana: 0, realisasi: 0 }, perDay,
  perCategory: [{ categoryId: "c-makan", name: "Makan", icon: "utensils", warna: "#F97316", spent: 100000, budget: null, sisa: null, status: "tanpa_budget" }],
  categoryBudgetTotal: 0,
};

describe("RingkasanView", () => {
  it("flags the spent and the remaining tiles from the same overBudget signal", async () => {
    server.use(http.get("*/api/daily/overview", () => HttpResponse.json(base)));
    renderWithClient(<RingkasanView />);
    expect(await screen.findByText("Melebihi budget")).toBeInTheDocument();
    for (const dd of screen.getAllByText("Rp100.000", { selector: "dd" })) expect(dd).toHaveClass("text-danger");
  });
});
