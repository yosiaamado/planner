import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { chooseMonth, chooseOption } from "@/test/pickers";
import { renderWithClient } from "@/test/render";
import { RencanaView } from "./rencana-view";

const replace = vi.fn();
let search = "from=2026-12";
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  useSearchParams: () => new URLSearchParams(search),
}));

let bodies: Record<string, unknown> = {};
beforeEach(() => {
  resetMockState();
  replace.mockClear();
  search = "from=2026-12";
  bodies = {};
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    const path = new URL(request.url).pathname;
    if (request.method !== "GET") bodies[`${request.method} ${path}`] = await request.clone().json();
  });
});

// Buttons stay disabled until the grid loads, which now waits for settings first.
async function enabledButton(name: string) {
  const btn = await screen.findByRole("button", { name });
  await waitFor(() => expect(btn).toBeEnabled());
  return btn;
}

const cellButton = (name: RegExp) => screen.findByRole("button", { name });

describe("RencanaView", () => {
  it("renders empty footer cells for months before bulanMulaiRencana", async () => {
    search = "from=2026-11";
    renderWithClient(<RencanaView />);
    await screen.findByRole("img", { name: /Pinjaman 15 jt, Januari 2027/ });
    const saldoRow = screen.getByRole("row", { name: /saldo/i });
    const cells = within(saldoRow).getAllByRole("cell");
    expect(within(cells[0]).getByLabelText("Tidak ada data")).toBeInTheDocument();
    expect(cells[1]).toHaveTextContent("Rp");
  });

  it("shows a locked loan cell as a lock, not an editable button", async () => {
    renderWithClient(<RencanaView />);
    const locked = await screen.findByRole("img", { name: /Pinjaman 15 jt, Januari 2027: Rp1.500.000, dikunci oleh pinjaman/ });
    expect(locked).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^Pinjaman 15 jt, Januari 2027/ })).not.toBeInTheDocument();
  });

  it("edits a manual cell and sends the contract body", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await cellButton(/^Paylater A, Desember 2026/));
    const dialog = await screen.findByRole("dialog");
    const nominal = within(dialog).getByLabelText("Nominal rencana");
    expect(nominal).toHaveValue("2.650.000");
    await user.clear(nominal);
    await user.type(nominal, "2500000");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(bodies["PUT /api/plans/cell"]).toEqual({ platformId: "p-paylater-a", bulan: "2026-12", nominal: 2500000 }));
  });

  it("clears a manual cell by sending nominal 0", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await cellButton(/^Paylater B, Desember 2026/));
    await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Kosongkan" }));
    await waitFor(() => expect(bodies["PUT /api/plans/cell"]).toEqual({ platformId: "p-paylater-b", bulan: "2026-12", nominal: 0 }));
  });

  it("fill dialog sends platformId, from, to, nominal and onlyEmpty", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await enabledButton("Isi nilai"));
    const dialog = await screen.findByRole("dialog");
    await chooseOption(user, within(dialog).getByLabelText("Platform"), "Paylater C");
    await chooseMonth(user, within(dialog).getByLabelText("Dari bulan"), "2027-02");
    await chooseMonth(user, within(dialog).getByLabelText("Sampai bulan"), "2027-04");
    await user.type(within(dialog).getByLabelText("Nominal per bulan"), "500000");
    await user.click(within(dialog).getByRole("button", { name: "Isi rencana" }));
    await waitFor(() =>
      expect(bodies["POST /api/plans/fill"]).toEqual({ platformId: "p-paylater-c", from: "2027-02", to: "2027-04", nominal: 500000, onlyEmpty: false }),
    );
  });

  it("shows the locked months when fill hits PLAN_LOCKED_BY_LOAN and keeps the dialog", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await enabledButton("Isi nilai"));
    const dialog = await screen.findByRole("dialog");
    await chooseOption(user, within(dialog).getByLabelText("Platform"), "Pinjaman 15 jt");
    await user.type(within(dialog).getByLabelText("Nominal per bulan"), "1000");
    await user.click(within(dialog).getByRole("button", { name: "Isi rencana" }));
    expect(await within(dialog).findByRole("alert")).toHaveTextContent(/Dikunci oleh pinjaman: Januari 2027/);
    expect(within(dialog).getByLabelText("Nominal per bulan")).toHaveValue("1.000");
  });

  it("copy month sends sourceMonth, targetMonth and overwrite; same month is blocked", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await enabledButton("Salin bulan"));
    const dialog = await screen.findByRole("dialog");
    await chooseMonth(user, within(dialog).getByLabelText("Ke bulan"), "2026-12");
    await user.click(within(dialog).getByRole("button", { name: "Salin rencana" }));
    expect(await within(dialog).findByText("Bulan sumber dan tujuan harus berbeda.")).toBeInTheDocument();
    await chooseMonth(user, within(dialog).getByLabelText("Ke bulan"), "2027-02");
    await user.click(within(dialog).getByRole("button", { name: "Salin rencana" }));
    await waitFor(() => expect(bodies["POST /api/plans/copy-month"]).toEqual({ sourceMonth: "2026-12", targetMonth: "2027-02", overwrite: false }));
  });

  it("isi gaji default fills only empty months for the pemasukan platform", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await enabledButton("Isi gaji default"));
    await waitFor(() =>
      expect(bodies["POST /api/plans/fill"]).toEqual({ platformId: "p-gaji", from: "2026-12", to: "2027-11", nominal: 9000000, onlyEmpty: true }),
    );
  });

  it("labels a negative month saldo with MINUS and a minus sign", async () => {
    server.use(
      http.get("*/api/plans/grid", () =>
        HttpResponse.json({
          months: ["2027-01"],
          groups: [{ jenis: "cicilan_utang", platforms: [{ platformId: "p-paylater-a", name: "Paylater A", isActive: true, total: 0, cells: {} }] }],
          summary: [{ bulan: "2027-01", masuk: 9000000, keluar: 19020000, sisa: -10020000, saldo: -1480000, tabunganAmanKumulatif: 0, expectedTabungan: 0, tabunganSesuaiTarget: 0, sisaCicilanKeDepan: 0, status: "minus", byJenis: { pemasukan: 0, pemasukan_tambahan: 0, pengeluaran_rutin: 0, cicilan_utang: 0 }, selisihRealisasiRencana: null }],
        }),
      ),
    );
    renderWithClient(<RencanaView />);
    expect(await screen.findByText("MINUS")).toBeInTheDocument();
    expect(screen.getByText("-Rp1.480.000")).toHaveClass("text-danger");
  });

  it("shows an error with retry when the grid fails", async () => {
    server.use(http.get("*/api/plans/grid", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<RencanaView />);
    expect(await screen.findByText("Rencana belum bisa dimuat")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Coba lagi" })).toBeEnabled();
  });

  it("shifts the window through the URL", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: "Geser ke bulan berikutnya" }));
    expect(replace).toHaveBeenCalledWith("/rencana?from=2027-06&to=2028-05", { scroll: false });
  });
});
