import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { DashboardView } from "@/components/dashboard/dashboard-view";
import { makeDashboard } from "@/mocks/fixtures";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";

vi.mock("recharts", () => import("@/test/recharts-stub"));

function dashboardOn(today: string, penyesuaianTerakhir: string | null = null) {
  server.use(http.get("*/api/dashboard", () => HttpResponse.json({ ...makeDashboard(), today, penyesuaianTerakhir })));
}

beforeEach(() => resetMockState());

describe("BalanceCheckReminder visibility", () => {
  it("shows inside the window and its button opens the sheet", async () => {
    dashboardOn("2026-12-22");
    const user = userEvent.setup();
    renderWithClient(<DashboardView />);
    const card = await screen.findByRole("region", { name: "Cek saldo sebelum gajian" });
    await user.click(within(card).getByRole("button", { name: "Sesuaikan saldo" }));
    expect(await screen.findByRole("dialog", { name: "Sesuaikan saldo" })).toBeInTheDocument();
  });

  it("is hidden the day before the window", async () => {
    dashboardOn("2026-12-21");
    renderWithClient(<DashboardView />);
    await screen.findByRole("heading", { name: "Ringkasan" });
    expect(screen.queryByText("Cek saldo sebelum gajian")).not.toBeInTheDocument();
  });

  it("is hidden once an adjustment was made inside the window", async () => {
    dashboardOn("2026-12-22", "2026-12-22");
    renderWithClient(<DashboardView />);
    await screen.findByRole("heading", { name: "Ringkasan" });
    expect(screen.queryByText("Cek saldo sebelum gajian")).not.toBeInTheDocument();
  });

  it("keeps the header button available outside the window", async () => {
    renderWithClient(<DashboardView />);
    expect(await screen.findByRole("button", { name: "Sesuaikan saldo" })).toBeInTheDocument();
  });
});
