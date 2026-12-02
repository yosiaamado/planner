import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { formatRupiah } from "@/lib/format";
import { makeDashboard } from "@/mocks/fixtures";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { BalanceAdjustSheet } from "./balance-adjust-sheet";

const toast = vi.hoisted(() => Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn() }));
vi.mock("sonner", () => ({ toast }));

let requests: { method: string; path: string; body: unknown }[] = [];

beforeEach(() => {
  resetMockState();
  requests = [];
  toast.mockClear();
  toast.success.mockClear();
  toast.error.mockClear();
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    if (request.method === "GET") return;
    const text = await request.clone().text();
    requests.push({ method: request.method, path: new URL(request.url).pathname, body: text ? JSON.parse(text) : null });
  });
  server.use(http.get("*/api/dashboard", () => HttpResponse.json({ ...makeDashboard(), today: "2026-12-24" })));
});

describe("BalanceAdjustSheet", () => {
  it("opens with the default date", async () => {
    renderWithClient(<BalanceAdjustSheet open onOpenChange={() => {}} />);
    expect(await screen.findByLabelText("Tanggal")).toHaveTextContent("24 Des 2026");
  });

  it("defaults to today, not a future H-1, earlier in the month", async () => {
    server.use(http.get("*/api/dashboard", () => HttpResponse.json({ ...makeDashboard(), today: "2026-12-10" })));
    renderWithClient(<BalanceAdjustSheet open onOpenChange={() => {}} />);
    expect(await screen.findByLabelText("Tanggal")).toHaveTextContent("10 Des 2026");
  });

  it("shows the recorded balance, the difference and the budget month", async () => {
    const user = userEvent.setup();
    renderWithClient(<BalanceAdjustSheet open onOpenChange={() => {}} />);
    await screen.findByText(formatRupiah(11_800_000));
    await user.type(screen.getByLabelText("Saldo nyata"), "11550000");
    expect(screen.getByText(formatRupiah(-250_000))).toBeInTheDocument();
    expect(screen.getByText("Ada pengeluaran yang belum dicatat")).toBeInTheDocument();
    expect(screen.getByText(/Desember 2026/)).toBeInTheDocument();
    await user.clear(screen.getByLabelText("Saldo nyata"));
    await user.type(screen.getByLabelText("Saldo nyata"), "11800000");
    expect(screen.getByText("Saldo sudah cocok")).toBeInTheDocument();
  });

  it("saves, then undoes through the toast", async () => {
    const user = userEvent.setup();
    const onOpenChange = vi.fn();
    const { client } = renderWithClient(<BalanceAdjustSheet open onOpenChange={onOpenChange} />);
    const invalidate = vi.spyOn(client, "invalidateQueries");
    await screen.findByText(formatRupiah(11_800_000));
    await user.type(screen.getByLabelText("Saldo nyata"), "11550000");
    await user.click(screen.getByRole("button", { name: "Simpan penyesuaian" }));

    await waitFor(() => expect(requests[0]).toMatchObject({ method: "POST", path: "/api/balance-adjustments", body: { tanggal: "2026-12-24", saldoNyata: 11_550_000 } }));
    expect(requests[0].body).not.toHaveProperty("catatan");
    await waitFor(() => expect(toast.success).toHaveBeenCalledWith("Saldo disesuaikan", expect.objectContaining({ action: expect.objectContaining({ label: "Urungkan" }) })));
    expect(onOpenChange).toHaveBeenCalledWith(false);

    toast.success.mock.calls[0][1].action.onClick();
    await waitFor(() => expect(requests.at(-1)).toMatchObject({ method: "DELETE", path: "/api/balance-adjustments/ba-1" }));
    await waitFor(() => expect(toast).toHaveBeenCalledWith("Penyesuaian dibatalkan"));
    const keys = invalidate.mock.calls.map((c) => JSON.stringify((c[0] as { queryKey: unknown }).queryKey));
    expect(keys).toEqual(expect.arrayContaining(['["dashboard"]', '["balance-adjustments"]']));
  });

  it("shows a 409 inline and keeps the sheet open", async () => {
    server.use(
      http.post("*/api/balance-adjustments", () =>
        HttpResponse.json(
          { status: 409, code: "BALANCE_ADJUSTMENT_OUT_OF_ORDER", detail: "Hapus penyesuaian tanggal 24 Des 2026 dulu untuk menyesuaikan tanggal sebelumnya.", tanggalTerakhir: "2026-12-24" },
          { status: 409, headers: { "Content-Type": "application/problem+json" } },
        ),
      ),
    );
    const user = userEvent.setup();
    const onOpenChange = vi.fn();
    renderWithClient(<BalanceAdjustSheet open onOpenChange={onOpenChange} />);
    await screen.findByText(formatRupiah(11_800_000));
    await user.type(screen.getByLabelText("Saldo nyata"), "11550000");
    await user.click(screen.getByRole("button", { name: "Simpan penyesuaian" }));
    const dialog = screen.getByRole("dialog");
    expect(await within(dialog).findByText(/Hapus penyesuaian tanggal 24 Des 2026 dulu/)).toBeInTheDocument();
    expect(onOpenChange).not.toHaveBeenCalled();
    expect(toast.success).not.toHaveBeenCalled();
  });

  it("asks for the real balance instead of silently doing nothing", async () => {
    const user = userEvent.setup();
    renderWithClient(<BalanceAdjustSheet open onOpenChange={() => {}} />);
    await screen.findByText(formatRupiah(11_800_000));
    await user.click(screen.getByRole("button", { name: "Simpan penyesuaian" }));
    expect(await screen.findByText("Isi saldo nyata.")).toBeInTheDocument();
    expect(requests).toHaveLength(0);
  });
});
