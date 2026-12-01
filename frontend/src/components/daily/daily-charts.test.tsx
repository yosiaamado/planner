import { render, screen, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { DailyOverview } from "@/lib/api/daily";
import { dailyLinks } from "@/mocks/fixtures-daily";
import { CategoryDonut, SpendBars, niceDailyAxis } from "./daily-charts";
import { SpendHeatmap, heatLevel } from "./spend-heatmap";

vi.mock("recharts", () => import("@/test/recharts-stub"));

const perDay = Array.from({ length: 31 }, (_, i) => ({ tanggal: `2026-12-${String(i + 1).padStart(2, "0")}`, expense: 0, income: 0 }));
perDay[0].expense = 45000;
perDay[8].expense = 120000;

const overview: DailyOverview = {
  bulan: "2026-12", today: "2026-12-10", daysInMonth: 31, remainingDays: 22, links: dailyLinks,
  budget: 2400000, spent: 165000, spentToday: 0, sisaBulanIni: 2235000, sisaPerHari: 101590, jatahHariIni: 101590, sisaHariIni: 101590,
  overBudget: false, income: { rencana: 0, realisasi: 0 }, perDay,
  perCategory: [
    { categoryId: "c-makan", name: "Makan", icon: "utensils", warna: "#F97316", spent: 45000, budget: null, sisa: null, status: "tanpa_budget" },
    { categoryId: "c-belanja", name: "Belanja", icon: "shopping-bag", warna: "#A855F7", spent: 120000, budget: null, sisa: null, status: "tanpa_budget" },
  ],
  categoryBudgetTotal: 0,
};

describe("daily charts", () => {
  it("lists day totals next to the bar chart for assistive tech", () => {
    render(<SpendBars overview={overview} />);
    const list = screen.getByRole("list", { name: "Pengeluaran per hari", hidden: true });
    const items = within(list).getAllByRole("listitem", { hidden: true });
    expect(items.map((i) => i.textContent)).toEqual(["1 Des 2026: Rp45.000", "9 Des 2026: Rp120.000"]);
  });

  it("lists category totals with their share beside the donut", () => {
    render(<CategoryDonut overview={overview} />);
    const list = screen.getByRole("list", { name: "Pengeluaran per kategori" });
    expect(within(list).getByText("Belanja")).toBeInTheDocument();
    expect(within(list).getByText("Rp120.000")).toBeInTheDocument();
    expect(within(list).getByText("73%")).toBeInTheDocument();
  });

  it("labels every calendar day and hatches days that have not happened", () => {
    render(<SpendHeatmap overview={overview} />);
    expect(screen.getByRole("listitem", { name: "9 Desember: Rp120.000" })).toBeInTheDocument();
    expect(screen.getByRole("listitem", { name: "2 Desember: tidak ada pengeluaran" })).toBeInTheDocument();
    expect(screen.getByRole("listitem", { name: "20 Desember: belum terjadi" })).toBeInTheDocument();
  });

  it("renders future-dated spend in the calendar instead of hiding it", () => {
    const withFuture = { ...overview, perDay: overview.perDay.map((d) => (d.tanggal === "2026-12-20" ? { ...d, expense: 300000 } : d)) };
    render(<SpendHeatmap overview={withFuture} />);
    expect(screen.getByRole("listitem", { name: "20 Desember: Rp300.000" })).toBeInTheDocument();
    expect(screen.getByRole("listitem", { name: "21 Desember: belum terjadi" })).toBeInTheDocument();
  });

  it("averages only the spend up to today, not future-dated entries", () => {
    const withFuture = { ...overview, spent: 465000, perDay: overview.perDay.map((d) => (d.tanggal === "2026-12-20" ? { ...d, expense: 300000 } : d)) };
    render(<SpendBars overview={withFuture} />);
    expect(screen.getByText("Rata-rata Rp16.500 per hari berjalan")).toBeInTheDocument();
  });

  it("scales heat levels against the busiest day", () => {
    expect([heatLevel(0, 100), heatLevel(1, 100), heatLevel(50, 100), heatLevel(100, 100)]).toEqual([0, 1, 2, 4]);
  });

  it("picks round Y-axis ticks for small daily amounts", () => {
    expect(niceDailyAxis(120000)).toEqual({ top: 150000, ticks: [0, 50000, 100000, 150000] });
  });

  it.each([0, 4_000, 45_000_000, 4.5e10, 9e13])("keeps the Y axis to a handful of ticks for a max of %s", (max) => {
    const { top, ticks } = niceDailyAxis(max);
    expect(ticks.length).toBeLessThanOrEqual(6);
    expect(ticks[0]).toBe(0);
    expect(top).toBeGreaterThanOrEqual(max);
  });

  it("uses round steps for very large amounts", () => {
    expect(niceDailyAxis(4.5e10)).toEqual({ top: 6e10, ticks: [0, 2e10, 4e10, 6e10] });
  });
});
