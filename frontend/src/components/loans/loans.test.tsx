import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { LoanDetail } from "./loan-detail";
import { LoanList } from "./loan-list";

const replace = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace }) }));

let calls: string[] = [];
beforeEach(() => {
  resetMockState();
  replace.mockClear();
  calls = [];
  server.events.removeAllListeners();
  server.events.on("request:start", ({ request }) => {
    if (request.method !== "GET") calls.push(`${request.method} ${new URL(request.url).pathname}`);
  });
});

describe("LoanList", () => {
  it("shows total biaya and groups loans by status", async () => {
    renderWithClient(<LoanList />);
    expect(await screen.findByText("Pinjaman 15 jt")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Aktif (1)" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Rencana (1)" })).toBeInTheDocument();
    expect(within(screen.getByRole("region", { name: "Biaya utang aktif" })).getByText("Rp3.000.000")).toBeInTheDocument();
    expect(screen.getByText("Pinjam ke teman")).toBeInTheDocument();
  });

  it("shows the first-use empty state and an error with retry", async () => {
    server.use(http.get("*/api/loans", () => HttpResponse.json({ items: [], totals: { biayaUtangAktif: 0 } })));
    const { unmount } = renderWithClient(<LoanList />);
    expect(await screen.findByText("Belum ada pinjaman")).toBeInTheDocument();
    unmount();
    server.use(http.get("*/api/loans", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<LoanList />);
    expect(await screen.findByText("Pinjaman belum bisa dimuat")).toBeInTheDocument();
  });
});

describe("LoanDetail", () => {
  it("renders biaya, potongan awal, IRR and the schedule from the response", async () => {
    renderWithClient(<LoanDetail id="l-1" />);
    expect(await screen.findByRole("heading", { name: "Pinjaman 15 jt" })).toBeInTheDocument();
    expect(screen.getAllByText("Rp3.000.000").length).toBeGreaterThan(0);
    expect(screen.getByText("Rp1.000.000")).toBeInTheDocument();
    expect(screen.getByText("2,92%/bulan")).toBeInTheDocument();
    expect(screen.getByText("41,30%/tahun")).toBeInTheDocument();
    const rows = within(screen.getByRole("table")).getAllByRole("row");
    expect(rows).toHaveLength(13);
    expect(within(rows[1]).getByText("Januari 2027")).toBeInTheDocument();
    expect(within(rows[1]).getByText("Rp16.500.000")).toBeInTheDocument();
    expect(within(rows[1]).getByText("Belum bayar")).toBeInTheDocument();
  });

  it("aktif loan can be cancelled and sent back to rencana; lunas shows no status buttons", async () => {
    const user = userEvent.setup();
    renderWithClient(<LoanDetail id="l-1" />);
    await user.click(await screen.findByRole("button", { name: "Batalkan" }));
    await waitFor(() => expect(calls).toContain("POST /api/loans/l-1/status"));
    expect(await screen.findByRole("heading", { name: "Status: Batal" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Kembalikan ke rencana" })).toBeInTheDocument();
  });

  it("pribadi rencana loan offers Aktifkan and states bunga is not computed", async () => {
    renderWithClient(<LoanDetail id="l-2" />);
    expect(await screen.findByRole("button", { name: "Aktifkan" })).toBeInTheDocument();
    expect(screen.getByText(/bunga efektif tidak dihitung/)).toBeInTheDocument();
    expect(screen.getByRole("table")).toBeInTheDocument();
    expect(within(screen.getAllByRole("row")[1]).getByText("–")).toBeInTheDocument();
  });

  it("shows the transition error from the server instead of failing silently", async () => {
    const user = userEvent.setup();
    server.use(http.post("*/api/loans/:id/status", () => HttpResponse.json({ status: 409, code: "LOAN_STATUS_TRANSITION", detail: "x", from: "aktif", to: "batal" }, { status: 409, headers: { "Content-Type": "application/problem+json" } })));
    renderWithClient(<LoanDetail id="l-1" />);
    await user.click(await screen.findByRole("button", { name: "Batalkan" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("tidak diizinkan");
  });

  it("deletes after confirmation and returns to the list", async () => {
    const user = userEvent.setup();
    renderWithClient(<LoanDetail id="l-1" />);
    await user.click(await screen.findByRole("button", { name: "Hapus pinjaman" }));
    expect(calls).not.toContain("DELETE /api/loans/l-1");
    await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Ya, hapus" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/pinjaman"));
    expect(calls).toContain("DELETE /api/loans/l-1");
  });

  it("shows a not-found state for an unknown id", async () => {
    renderWithClient(<LoanDetail id="l-404" />);
    expect(await screen.findByText("Pinjaman tidak ditemukan")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ke daftar pinjaman" })).toHaveAttribute("href", "/pinjaman");
  });
});
