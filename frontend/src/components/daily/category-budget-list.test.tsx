import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import { todayJakarta } from "@/lib/month";
import { dailyMock, resetDailyMock } from "@/mocks/handlers/daily";
import { renderWithClient } from "@/test/render";
import { CategoryBudgetList } from "./category-budget-list";

const bulan = todayJakarta().slice(0, 7);

function seed(budgets: [string, number][], spent: Record<string, number>) {
  dailyMock.entries = Object.entries(spent).map(([categoryId, nominal], i) => {
    const c = dailyMock.categories.find((x) => x.id === categoryId)!;
    return { id: `s-${i}`, kind: "expense", tanggal: `${bulan}-01`, bulan, nominal, catatan: null, categoryId, categoryName: c.name, categoryIcon: c.icon, categoryWarna: c.warna, platformId: "p-biaya", createdAt: `${bulan}-01T10:00:00+07:00`, updatedAt: `${bulan}-01T10:00:00+07:00` };
  });
  dailyMock.budgets = budgets.map(([categoryId, nominal]) => ({ categoryId, bulan, nominal }));
}

beforeEach(() => resetDailyMock());

describe("CategoryBudgetList", () => {
  it("states how much a category went over, in words", async () => {
    seed([["c-makan", 1200000]], { "c-makan": 1250000 });
    renderWithClient(<CategoryBudgetList bulan={bulan} />);
    expect(await screen.findByText("Melebihi Rp50.000")).toBeInTheDocument();
    expect(screen.getByRole("progressbar", { name: "Terpakai Makan" })).toHaveAttribute("aria-valuenow", "100");
  });

  it("flags near-limit, safe and unbudgeted categories differently", async () => {
    seed([["c-transport", 300000], ["c-makan", 1000000]], { "c-transport": 270000, "c-makan": 100000, "c-belanja": 20000 });
    renderWithClient(<CategoryBudgetList bulan={bulan} />);
    expect(await screen.findByText("Hampir habis, sisa Rp30.000")).toBeInTheDocument();
    expect(screen.getByText("Sisa Rp900.000")).toBeInTheDocument();
    expect(screen.getAllByText("Belum ada budget").length).toBeGreaterThan(0);
  });

  it("warns when category budgets add up to more than the monthly budget", async () => {
    seed([["c-makan", 1500000], ["c-transport", 1000000]], {});
    renderWithClient(<CategoryBudgetList bulan={bulan} />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Total budget kategori Rp2.500.000 melebihi budget bulanan Rp2.400.000.");
  });

  it("saves a budget for a category and 0 removes it", async () => {
    const user = userEvent.setup();
    seed([], {});
    renderWithClient(<CategoryBudgetList bulan={bulan} />);
    await user.click(await screen.findByRole("button", { name: "Atur budget Makan" }));
    await user.type(screen.getByLabelText("Budget bulan ini"), "1200000");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(dailyMock.budgets).toEqual([{ categoryId: "c-makan", bulan, nominal: 1200000 }]));
    expect(await screen.findByText("Sisa Rp1.200.000")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Atur budget Makan" }));
    await user.clear(screen.getByLabelText("Budget bulan ini"));
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(dailyMock.budgets).toEqual([]));
  });

  it("copies last month's budgets", async () => {
    const user = userEvent.setup();
    seed([], {});
    dailyMock.budgets = [{ categoryId: "c-makan", bulan: "2000-01", nominal: 5 }];
    renderWithClient(<CategoryBudgetList bulan="2000-02" />);
    await user.click(await screen.findByRole("button", { name: "Salin bulan lalu" }));
    await waitFor(() => expect(dailyMock.budgets.some((b) => b.bulan === "2000-02" && b.categoryId === "c-makan")).toBe(true));
  });
});
