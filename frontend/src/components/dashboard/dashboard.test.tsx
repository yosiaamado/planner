import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { makeDashboard } from "@/mocks/fixtures";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { DashboardView } from "./dashboard-view";

vi.mock("recharts", () => import("@/test/recharts-stub"));

beforeEach(() => resetMockState());

describe("DashboardView", () => {
  it("shows the red minus warning for Januari 2027", async () => {
    renderWithClient(<DashboardView />);
    expect(await screen.findByText("Januari 2027 diproyeksikan minus Rp1.480.000")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent("MINUS");
  });

  it("falls back to the yellow buffer warning when nothing goes negative", async () => {
    const d = makeDashboard();
    d.peringatan = [{ level: "buffer", bulan: "2027-03", saldo: 300000 }];
    server.use(http.get("*/api/dashboard", () => HttpResponse.json(d)));
    renderWithClient(<DashboardView />);
    expect(await screen.findByText(/Maret 2027 diproyeksikan di bawah buffer/)).toBeInTheDocument();
  });

  it("lists only belum_bayar and sebagian bills", async () => {
    const d = makeDashboard();
    d.tagihanBelumLunas = [
      { ...d.tagihanBelumLunas[2], status: "sebagian", realisasi: 2000000, sisa: 650000 },
      { ...d.tagihanBelumLunas[3] },
      { ...d.tagihanBelumLunas[4], status: "lunas", sisa: 0, realisasi: 1000000 },
    ];
    server.use(http.get("*/api/dashboard", () => HttpResponse.json(d)));
    renderWithClient(<DashboardView />);
    expect(await screen.findByRole("button", { name: /Catat pembayaran Paylater A/ })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Catat pembayaran Paylater B/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Catat pembayaran Paylater C/ })).not.toBeInTheDocument();
  });

  it("opens the form prefilled with the platform and remaining amount when a bill is tapped", async () => {
    const user = userEvent.setup();
    renderWithClient(<DashboardView />);
    await user.click(await screen.findByRole("button", { name: /Catat pembayaran Paylater A/ }));
    const dialog = await screen.findByRole("dialog");
    await waitFor(() => expect(within(dialog).getByLabelText("Nominal")).toHaveValue("2.650.000"));
    expect(within(dialog).getByLabelText("Platform")).toHaveDisplayValue("Paylater A");
  });

  it("shows the bills gauge as 'x dari y lunas' with a progressbar", async () => {
    renderWithClient(<DashboardView />);
    expect(await screen.findByText("0 dari 8 lunas")).toBeInTheDocument();
    expect(screen.getByRole("progressbar", { name: "Tagihan lunas" })).toHaveAttribute("aria-valuetext", "0 dari 8 lunas");
  });

  it("shows the calm insight when nothing is projected below buffer", async () => {
    const d = makeDashboard();
    d.peringatan = [];
    server.use(http.get("*/api/dashboard", () => HttpResponse.json(d)));
    renderWithClient(<DashboardView />);
    expect(await screen.findByRole("status")).toHaveTextContent(/aman di atas buffer/);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("lists the spending composition as an accessible list with percentages", async () => {
    renderWithClient(<DashboardView />);
    const list = await screen.findByRole("list", { name: "Komposisi pengeluaran bulan ini" });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(6);
    expect(within(list).getByText("Biaya hidup")).toBeInTheDocument();
    expect(within(list).getByText("Lainnya")).toBeInTheDocument();
    expect(items[0]).toHaveTextContent("%");
  });

  it("shows an error with retry when the request fails", async () => {
    server.use(http.get("*/api/dashboard", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<DashboardView />);
    expect(await screen.findByText("Dashboard belum bisa dimuat")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Coba lagi" })).toBeEnabled();
  });
});
