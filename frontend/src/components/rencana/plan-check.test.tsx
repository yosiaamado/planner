import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { PlanCellStatus, PlanGrid } from "@/lib/api/plans";
import { resetMockState, state } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { RencanaView } from "./rencana-view";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams("from=2026-12&to=2027-01"),
}));

const cellStatus = (over: Partial<PlanCellStatus> = {}): PlanCellStatus => ({
  rencana: 1500000, realisasi: 0, sisa: 1500000, lebih: 0, status: "belum", checked: false, ditandaiLunas: false, checkable: true, check: null, ...over,
});
const summaryRow = (bulan: string) => ({
  bulan, masuk: 9000000, keluar: 3000000, sisa: 6000000, saldo: 8000000, tabunganAmanKumulatif: 0, expectedTabungan: 0, tabunganSesuaiTarget: 0, sisaCicilanKeDepan: 0, status: "aman",
  byJenis: { pemasukan: 0, pemasukan_tambahan: 0, biaya_tetap: 0, pengeluaran_rutin: 0, cicilan_utang: 0 }, selisihRealisasiRencana: null, realisasiSisa: null, mutasiTabungan: 0, tabungan: 0, totalAset: 8000000,
});
const row = (platformId: string, name: string, status: Record<string, PlanCellStatus>, extra: object = {}) => ({
  platformId, name, isActive: true, total: 1500000, dailyLink: null, cells: { "2026-12": { nominal: 1500000, manualNominal: 1500000, loanNominal: 0, loanIds: [], locked: false } }, status, ...extra,
});

function grid(over: { tabungan?: unknown } = {}): PlanGrid {
  return {
    months: ["2026-12", "2027-01"],
    groups: [
      { jenis: "pemasukan", platforms: [row("p-gaji", "Gaji", { "2026-12": cellStatus({ status: "lunas", checked: true, realisasi: 1500000, sisa: 0, check: { autoId: null, autoNominal: null } }) })] },
      {
        jenis: "cicilan_utang",
        platforms: [
          row("p-a", "Paylater A", { "2026-12": cellStatus({ status: "sebagian", realisasi: 500000, sisa: 1000000 }) }),
          row("p-d", "Daily", { "2026-12": cellStatus({ checkable: false }) }, { dailyLink: "expense" }),
          row("p-t", "Tagihan X", { "2026-12": cellStatus({ status: "lunas", ditandaiLunas: true, checkable: false, sisa: 0 }) }),
        ],
      },
    ],
    tabungan: over.tabungan ?? {
      total: 1000000,
      cells: { "2026-12": { nominal: 1000000 } },
      status: { "2026-12": cellStatus({ rencana: 1000000, sisa: 0, status: "lunas", checked: true, realisasi: 1000000, check: { autoId: "s-1", autoNominal: 1000000 } }) },
    },
    summary: [summaryRow("2026-12"), summaryRow("2027-01")],
  } as unknown as PlanGrid;
}

let bodies: Record<string, unknown> = {};
let urls: string[] = [];
function useGrid(g: PlanGrid) {
  server.use(http.get("*/api/plans/grid", () => HttpResponse.json(g)));
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-10T05:00:00Z"));
  resetMockState();
  bodies = {};
  urls = [];
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    const url = new URL(request.url);
    if (request.method !== "GET") urls.push(`${request.method} ${url.pathname}${url.search}`);
    if (request.method === "POST" || request.method === "PUT") bodies[`${request.method} ${url.pathname}`] = await request.clone().json();
  });
});

afterEach(() => vi.useRealTimers());

describe("plan check cells", () => {
  it("renders the status circle in the status tone for months up to current, nothing in a future month", async () => {
    useGrid(grid());
    renderWithClient(<RencanaView />);
    const checkbox = await screen.findByRole("checkbox", { name: "Centang Paylater A Desember 2026" });
    expect(checkbox.querySelector("[data-tone]")).toHaveAttribute("data-tone", "sebagian");
    expect(screen.getByRole("checkbox", { name: "Centang Gaji Desember 2026" }).querySelector("[data-tone]")).toHaveAttribute("data-tone", "penuh");
    expect(screen.getByRole("checkbox", { name: "Centang Tabungan Desember 2026" }).querySelector("[data-tone]")).toHaveAttribute("data-tone", "penuh");
    expect(checkbox).not.toBeChecked();
    expect(screen.queryByRole("checkbox", { name: /Januari 2027/ })).not.toBeInTheDocument();
  });

  it("focusing the circle shows a tooltip with status, rencana, realisasi and sisa", async () => {
    const user = userEvent.setup();
    useGrid(grid());
    renderWithClient(<RencanaView />);
    const checkbox = await screen.findByRole("checkbox", { name: "Centang Paylater A Desember 2026" });
    checkbox.focus();
    const tip = await screen.findByRole("tooltip");
    expect(within(tip).getByText("Sebagian")).toBeInTheDocument();
    expect(checkbox).toHaveAttribute("aria-describedby", tip.id);
    expect(checkbox).toHaveAttribute("aria-checked", "mixed");
    expect(within(tip).getByText("Rencana").nextSibling).toHaveTextContent("Rp1.500.000");
    expect(within(tip).getByText("Realisasi").nextSibling).toHaveTextContent("Rp500.000");
    expect(within(tip).getByText("Sisa").nextSibling).toHaveTextContent("Rp1.000.000");
    expect(within(tip).queryByText("Lebih")).not.toBeInTheDocument();
    await user.keyboard("{Escape}");
    await waitFor(() => expect(screen.queryByRole("tooltip")).not.toBeInTheDocument());
  });

  it("hovering the amount shows the tooltip, including the tagihan note", async () => {
    const user = userEvent.setup();
    useGrid(grid());
    renderWithClient(<RencanaView />);
    await user.hover(await screen.findByRole("button", { name: /^Tagihan X, Desember 2026/ }));
    const tip = await screen.findByRole("tooltip");
    expect(within(tip).getByText("Lunas")).toBeInTheDocument();
    expect(within(tip).getByText("Sudah ditandai lunas dari Tagihan")).toBeInTheDocument();
  });

  it("on touch, tapping the amount opens a popover with an Ubah button instead of editing", async () => {
    const user = userEvent.setup();
    const real = window.matchMedia;
    window.matchMedia = ((q: string) => ({ matches: q === "(hover: none)", media: q, addEventListener() {}, removeEventListener() {} })) as unknown as typeof window.matchMedia;
    try {
      useGrid(grid());
      renderWithClient(<RencanaView />);
      await user.click(await screen.findByRole("button", { name: /^Paylater A, Desember 2026/ }));
      const pop = await screen.findByRole("dialog", { name: "Detail status" });
      expect(within(pop).getByText("Sebagian")).toBeInTheDocument();
      expect(screen.queryByRole("textbox")).not.toBeInTheDocument();
      await user.click(within(pop).getByRole("button", { name: "Ubah" }));
      expect(await screen.findByRole("textbox", { name: "Rencana Paylater A, Desember 2026" })).toBeInTheDocument();
    } finally {
      window.matchMedia = real;
    }
  });

  it("keeps each checkbox busy independently while two checks are in flight", async () => {
    const user = userEvent.setup();
    let release: () => void = () => {};
    const gate = new Promise<void>((r) => (release = r));
    const slow = async () => {
      await gate;
      return HttpResponse.json(cellStatus(), { status: 201 });
    };
    server.use(http.post("*/api/plans/checks", slow), http.post("*/api/savings/plan-checks", slow));
    useGrid(grid({ tabungan: { total: 1000000, cells: { "2026-12": { nominal: 1000000 } }, status: { "2026-12": cellStatus({ rencana: 1000000 }) } } }));
    renderWithClient(<RencanaView />);
    const a = await screen.findByRole("checkbox", { name: "Centang Paylater A Desember 2026" });
    const tab = screen.getByRole("checkbox", { name: "Centang Tabungan Desember 2026" });
    await user.click(a);
    await user.click(tab);
    expect(a).toBeDisabled();
    expect(tab).toBeDisabled();
    release();
  });

  it("deleting the auto transaction elsewhere drops the check", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("checkbox", { name: "Centang Paylater A Desember 2026" }));
    await waitFor(() => expect(screen.getByRole("checkbox", { name: "Centang Paylater A Desember 2026" })).toBeChecked());
    const auto = state.transactions.find((t) => t.keterangan === "Realisasi rencana");
    expect(auto).toBeDefined();
    await fetch(`/api/transactions/${auto?.id}`, { method: "DELETE" });
    expect(state.planChecks).toHaveLength(0);
  });

  it("unchecking the tabungan row is refused when the balance would go negative", async () => {
    const user = userEvent.setup();
    state.planChecks.push({ platformId: null, bulan: "2026-12", autoId: "s-1", autoNominal: 1000000 });
    state.savingsPlans.push({ bulan: "2026-12", nominal: 1000000 });
    state.savingsEntries.push(
      { id: "s-1", tanggal: "2026-12-01", bulanAnggaran: "2026-12", tipe: "setor", nominal: 1000000, keterangan: "Setoran rencana", createdAt: "2026-12-01T09:00:00+07:00" },
      { id: "s-2", tanggal: "2026-12-05", bulanAnggaran: "2026-12", tipe: "tarik", nominal: 1000000, keterangan: null, createdAt: "2026-12-05T09:00:00+07:00" },
    );
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("checkbox", { name: "Centang Tabungan Desember 2026" }));
    const dialog = await screen.findByRole("dialog");
    await user.click(within(dialog).getByRole("button", { name: "Batalkan centang" }));
    expect(await within(dialog).findByRole("alert")).toHaveTextContent(/saldo tabungan akan minus/);
    expect(state.planChecks).toHaveLength(1);
  });

  it("footer labels are capitalised without title-casing", async () => {
    renderWithClient(<RencanaView />);
    const label = await screen.findByRole("rowheader", { name: "Saldo utama" });
    expect(label).not.toHaveClass("capitalize");
    expect(screen.getByRole("rowheader", { name: "Masuk" })).toBeInTheDocument();
  });

  it("income lunas renders Diterima", async () => {
    useGrid(grid());
    renderWithClient(<RencanaView />);
    (await screen.findByRole("checkbox", { name: "Centang Gaji Desember 2026" })).focus();
    expect(within(await screen.findByRole("tooltip")).getByText("Diterima")).toBeInTheDocument();
  });

  it("tabungan lunas renders Disetor", async () => {
    useGrid(grid());
    renderWithClient(<RencanaView />);
    (await screen.findByRole("checkbox", { name: "Centang Tabungan Desember 2026" })).focus();
    expect(within(await screen.findByRole("tooltip")).getByText("Disetor")).toBeInTheDocument();
  });

  it("daily-linked row has no checkbox", async () => {
    useGrid(grid());
    renderWithClient(<RencanaView />);
    await screen.findByRole("checkbox", { name: "Centang Paylater A Desember 2026" });
    expect(screen.queryByRole("checkbox", { name: /Centang Daily/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("img", { name: /Status Daily/ })).not.toBeInTheDocument();
  });

  it("tandai lunas cell is checked and disabled", async () => {
    useGrid(grid());
    renderWithClient(<RencanaView />);
    const box = await screen.findByRole("checkbox", { name: "Centang Tagihan X Desember 2026" });
    expect(box).toBeChecked();
    expect(box).toBeDisabled();
  });

  it("checking posts platformId and bulan and refetches the grid", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    const box = await screen.findByRole("checkbox", { name: "Centang Paylater A Desember 2026" });
    expect(box).not.toBeChecked();
    await user.click(box);
    await waitFor(() => expect(bodies["POST /api/plans/checks"]).toEqual({ platformId: "p-paylater-a", bulan: "2026-12" }));
    await waitFor(() => expect(screen.getByRole("checkbox", { name: "Centang Paylater A Desember 2026" })).toBeChecked());
  });

  it("unchecking with auto transaction confirms then deletes", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("checkbox", { name: "Centang Paylater A Desember 2026" }));
    await waitFor(() => expect(screen.getByRole("checkbox", { name: "Centang Paylater A Desember 2026" })).toBeChecked());
    await user.click(screen.getByRole("checkbox", { name: "Centang Paylater A Desember 2026" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText(/^Transaksi otomatis Rp\d[\d.]* juga akan dihapus\.$/)).toBeInTheDocument();
    expect(urls.some((u) => u.startsWith("DELETE"))).toBe(false);
    await user.click(within(dialog).getByRole("button", { name: "Batalkan centang" }));
    await waitFor(() => expect(urls).toContain("DELETE /api/plans/checks?platformId=p-paylater-a&bulan=2026-12"));
    await waitFor(() => expect(screen.getByRole("checkbox", { name: "Centang Paylater A Desember 2026" })).not.toBeChecked());
  });

  it("unchecking without an auto transaction deletes right away", async () => {
    const user = userEvent.setup();
    useGrid(grid());
    server.use(http.delete("*/api/plans/checks", () => new HttpResponse(null, { status: 204 })));
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("checkbox", { name: "Centang Gaji Desember 2026" }));
    await waitFor(() => expect(urls).toContain("DELETE /api/plans/checks?platformId=p-gaji&bulan=2026-12"));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("shows the API detail when checking fails", async () => {
    const user = userEvent.setup();
    server.use(
      http.post("*/api/plans/checks", () =>
        HttpResponse.json({ status: 409, code: "PLAN_ALREADY_CHECKED", detail: "Rencana ini sudah dicentang." }, { status: 409, headers: { "Content-Type": "application/problem+json" } }),
      ),
    );
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("checkbox", { name: "Centang Paylater A Desember 2026" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Rencana ini sudah dicentang.");
  });

  it("checking the tabungan row posts to the savings endpoint", async () => {
    const user = userEvent.setup();
    useGrid(grid({ tabungan: { total: 1000000, cells: { "2026-12": { nominal: 1000000 } }, status: { "2026-12": cellStatus({ rencana: 1000000, sisa: 1000000 }) } } }));
    server.use(http.post("*/api/savings/plan-checks", () => HttpResponse.json(cellStatus(), { status: 201 })));
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("checkbox", { name: "Centang Tabungan Desember 2026" }));
    await waitFor(() => expect(bodies["POST /api/savings/plan-checks"]).toEqual({ bulan: "2026-12" }));
  });

  it("tabungan fill sends the range to /api/savings/plan/fill", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: "Isi beberapa bulan" }));
    const dialog = await screen.findByRole("dialog");
    await user.type(within(dialog).getByLabelText("Nominal per bulan"), "500000");
    await user.click(within(dialog).getByRole("button", { name: "Isi rencana" }));
    await waitFor(() => expect(bodies["POST /api/savings/plan/fill"]).toEqual({ from: "2026-12", to: "2027-01", nominal: 500000, onlyEmpty: false }));
  });
});
