import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { describe, expect, it, vi } from "vitest";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { HistoryView } from "./history-view";

vi.mock("./history-chart", () => ({ default: () => null }));

describe("HistoryView", () => {
  it("lists the legacy months newest first with the platform items on expand", async () => {
    const user = userEvent.setup();
    renderWithClient(<HistoryView />);
    expect(await screen.findByText("2026", { selector: "h2" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.getByText("2024", { selector: "h2" })).toBeInTheDocument();
    const first = screen.getByText("September 2024");
    const item = first.closest("details")!;
    await user.click(first);
    expect(within(item).getByText("Paylater B")).toBeInTheDocument();
    expect(within(item).getByText("Rp1.870.000")).toBeInTheDocument();
    expect(within(item).getAllByText("Lunas")).not.toHaveLength(0);
    const months = screen.getAllByText(/^(September|November) \d{4}$/).map((e) => e.textContent);
    expect(months.indexOf("November 2026")).toBeLessThan(months.indexOf("September 2024"));
  });

  it("shows an empty state when there is no legacy data", async () => {
    server.use(http.get("*/api/history", () => HttpResponse.json({ months: [] })));
    renderWithClient(<HistoryView />);
    expect(await screen.findByText("Belum ada data lama")).toBeInTheDocument();
  });

  it("shows an error with retry", async () => {
    server.use(http.get("*/api/history", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<HistoryView />);
    expect(await screen.findByText("Riwayat belum bisa dimuat")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Coba lagi" })).toBeEnabled();
  });
});
