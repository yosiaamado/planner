import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it } from "vitest";
import { makeDashboard } from "@/mocks/fixtures";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { DashboardView } from "./dashboard-view";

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

  it("shows an error with retry when the request fails", async () => {
    server.use(http.get("*/api/dashboard", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<DashboardView />);
    expect(await screen.findByText("Dashboard belum bisa dimuat")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Coba lagi" })).toBeEnabled();
  });
});
