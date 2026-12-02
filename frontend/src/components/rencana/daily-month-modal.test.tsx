import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { platformMonth, resetDailyReportsMock } from "@/mocks/handlers/daily-reports";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { RencanaView } from "./rencana-view";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams("from=2026-12&to=2027-02"),
}));

beforeEach(() => {
  resetMockState();
  resetDailyReportsMock();
});

describe("Daily month modal", () => {
  it("marks the linked row and opens the month's entries grouped by day and category", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    const rowHeader = await screen.findByRole("rowheader", { name: /Biaya hidup/ });
    expect(within(rowHeader).getByText("Daily Budget")).toBeInTheDocument();

    await user.click(await screen.findByRole("button", { name: /^Biaya hidup, Desember 2026/ }));
    const dialog = await screen.findByRole("dialog");
    expect(await within(dialog).findByText("Kamis, 10 Desember")).toBeInTheDocument();
    expect(within(dialog).getByText("Kamis, 3 Desember")).toBeInTheDocument();
    expect(within(dialog).getAllByText(/\d+ catatan/)).toHaveLength(3);
    expect(within(dialog).getByText("Makan malam")).toBeInTheDocument();
    expect(within(dialog).getByRole("link", { name: /Buka di Daily Budget/ })).toHaveAttribute("href", "/daily?bulan=2026-12");
  });

  it("says so when the server truncated the entries list", async () => {
    server.use(http.get("*/api/daily/platform-month", () => HttpResponse.json({ ...platformMonth("p-hidup", "2026-12"), truncated: true })));
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Biaya hidup, Desember 2026/ }));
    const dialog = await screen.findByRole("dialog");
    expect(await within(dialog).findByText(/Menampilkan 2\.000 catatan terbaru/)).toBeInTheDocument();
  });

  it("edits a platform that is not linked inline, without the daily modal", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Paylater A, Desember 2026/ }));
    expect(await screen.findByRole("textbox", { name: "Rencana Paylater A, Desember 2026" })).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /Buka di Daily Budget/ })).not.toBeInTheDocument();
  });

  it("still lets the user edit the linked plan through Ubah rencana", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Biaya hidup, Desember 2026/ }));
    const dialog = await screen.findByRole("dialog");
    await user.click(await within(dialog).findByRole("button", { name: "Ubah rencana" }));
    expect(await screen.findByLabelText("Nominal rencana")).toHaveValue("3.000.000");
  });

  it("shows an empty state for a month without entries", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Biaya hidup, Januari 2027/ }));
    expect(await screen.findByText(/Belum ada catatan harian di bulan ini/)).toBeInTheDocument();
  });

  it("shows an error with retry that recovers", async () => {
    const user = userEvent.setup();
    let fail = true;
    server.use(
      http.get("*/api/daily/platform-month", () =>
        fail
          ? new HttpResponse(null, { status: 500 })
          : HttpResponse.json({ platformId: "p-hidup", platformName: "Biaya hidup", kind: "expense", bulan: "2026-12", rencana: 3000000, realisasi: 0, dailyTotal: 0, otherTotal: 0, days: [], categories: [] }),
      ),
    );
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Biaya hidup, Desember 2026/ }));
    expect(await screen.findByText(/Catatan harian belum bisa dimuat/)).toBeInTheDocument();
    fail = false;
    await user.click(screen.getByRole("button", { name: "Coba lagi" }));
    await waitFor(() => expect(screen.queryByText(/Catatan harian belum bisa dimuat/)).not.toBeInTheDocument());
  });
});
