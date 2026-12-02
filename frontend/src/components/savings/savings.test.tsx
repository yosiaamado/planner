import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState, state } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { SavingsView } from "./savings-view";

let bodies: Record<string, unknown> = {};

const entry = (id: string, tanggal: string, tipe: "setor" | "tarik", nominal: number, keterangan: string | null = null) => ({
  id, tanggal, bulanAnggaran: tanggal.slice(0, 7), tipe, nominal, keterangan, createdAt: `${tanggal}T09:00:00+07:00`,
});

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-10T05:00:00Z"));
  resetMockState();
  bodies = {};
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    if (request.method === "POST") bodies[new URL(request.url).pathname] = await request.clone().json();
  });
});
afterEach(() => vi.useRealTimers());

function seed() {
  state.savingsEntries.push(entry("a", "2026-12-05", "setor", 1_000_000), entry("b", "2026-12-08", "tarik", 500_000, "Servis motor"));
  state.planChecks.push({ platformId: null, bulan: "2026-12", autoId: "a", autoNominal: 1_000_000 });
}

describe("SavingsView", () => {
  it("lists entries newest first with running balance", async () => {
    seed();
    renderWithClient(<SavingsView />);
    const items = within(await screen.findByRole("list")).getAllByRole("listitem");
    expect(items).toHaveLength(2);
    expect(items[0]).toHaveTextContent("Tarik");
    expect(items[0]).toHaveTextContent("Servis motor");
    expect(items[0]).toHaveTextContent("Saldo Rp500.000");
    expect(items[1]).toHaveTextContent("Saldo Rp1.000.000");
    expect(items[1]).toHaveTextContent("Dari rencana");
    expect(screen.getByText("Saldo tabungan")).toBeInTheDocument();
  });

  it("shows the empty state when there are no entries", async () => {
    renderWithClient(<SavingsView />);
    expect(await screen.findByText("Belum ada catatan tabungan.")).toBeInTheDocument();
  });

  it("the dashed tile expands into an inline form without a dialog and Batal collapses it", async () => {
    const user = userEvent.setup();
    renderWithClient(<SavingsView />);
    const tile = await screen.findByRole("button", { name: "Tambah setor/tarik" });
    await user.click(tile);
    const form = await screen.findByRole("form", { name: "Tambah setor/tarik" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(within(form).getByRole("heading", { name: "Setor ke tabungan" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Tambah setor/tarik" })).not.toBeInTheDocument();
    await user.click(within(form).getByRole("button", { name: "Batal" }));
    expect(screen.queryByRole("form", { name: "Tambah setor/tarik" })).not.toBeInTheDocument();
    expect(await screen.findByRole("button", { name: "Tambah setor/tarik" })).toHaveFocus();
    expect(Object.keys(bodies)).toHaveLength(0);
  });

  it("setor posts the entry from the inline form and collapses it", async () => {
    const user = userEvent.setup();
    renderWithClient(<SavingsView />);
    await user.click(await screen.findByRole("button", { name: "Tambah setor/tarik" }));
    const form = await screen.findByRole("form", { name: "Tambah setor/tarik" });
    await user.type(within(form).getByLabelText("Nominal"), "250000");
    await user.type(within(form).getByLabelText("Keterangan (opsional)"), "Bonus");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(bodies["/api/savings/entries"]).toEqual({ tanggal: "2026-12-10", tipe: "setor", nominal: 250000, keterangan: "Bonus" }));
    expect(await screen.findByText("Bonus · Anggaran Desember 2026")).toBeInTheDocument();
    expect(screen.queryByRole("form", { name: "Tambah setor/tarik" })).not.toBeInTheDocument();
  });

  it("heading follows the chosen jenis", async () => {
    const user = userEvent.setup();
    renderWithClient(<SavingsView />);
    await user.click(await screen.findByRole("button", { name: "Tambah setor/tarik" }));
    const form = await screen.findByRole("form", { name: "Tambah setor/tarik" });
    await user.click(within(form).getByRole("radio", { name: "Tarik" }));
    expect(within(form).getByRole("heading", { name: "Tarik dari tabungan" })).toBeInTheDocument();
  });

  it("tarik over balance shows SAVINGS_INSUFFICIENT inline and keeps the form", async () => {
    const user = userEvent.setup();
    renderWithClient(<SavingsView />);
    await user.click(await screen.findByRole("button", { name: "Tambah setor/tarik" }));
    const form = await screen.findByRole("form", { name: "Tambah setor/tarik" });
    await user.click(within(form).getByRole("radio", { name: "Tarik" }));
    await user.type(within(form).getByLabelText("Nominal"), "100000");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    expect(await within(form).findByRole("alert")).toHaveTextContent("Saldo tabungan tidak cukup. Maksimal penarikan pada tanggal ini Rp0.");
    expect(within(form).getByLabelText("Nominal")).toHaveValue("100.000");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("delete 409 shows the detail and deleting a free entry removes it", async () => {
    seed();
    const user = userEvent.setup();
    renderWithClient(<SavingsView />);
    await user.click(await screen.findByRole("button", { name: /^Hapus catatan 5 Des 2026/ }));
    let dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Hapus catatan ini?")).toBeInTheDocument();
    await user.click(within(dialog).getByRole("button", { name: "Ya, hapus" }));
    expect(await within(dialog).findByRole("alert")).toHaveTextContent(/Tidak bisa dihapus: saldo tabungan akan minus/);
    expect(state.savingsEntries).toHaveLength(2);
    await user.click(within(dialog).getByRole("button", { name: "Batal" }));
    await user.click(screen.getByRole("button", { name: /^Hapus catatan 8 Des 2026/ }));
    dialog = await screen.findByRole("dialog");
    await user.click(within(dialog).getByRole("button", { name: "Ya, hapus" }));
    await waitFor(() => expect(state.savingsEntries).toHaveLength(1));
  });

  it("shows an error with retry when the ledger fails", async () => {
    const { http, HttpResponse } = await import("msw");
    server.use(http.get("*/api/savings", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<SavingsView />);
    expect(await screen.findByText("Tabungan belum bisa dimuat")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Coba lagi" })).toBeEnabled();
  });
});
