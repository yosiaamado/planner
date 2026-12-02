import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PlanGrid } from "@/lib/api/plans";
import { resetMockState, state } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { RencanaView } from "./rencana-view";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams("from=2026-12&to=2027-01"),
}));

const manual = { nominal: 1500000, manualNominal: 1500000, loanNominal: 0, loanIds: [], locked: false };
const row = (platformId: string, name: string, cells: object, extra: object = {}) => ({ platformId, name, isActive: true, total: 0, dailyLink: null, cells, status: {}, ...extra });

function grid(): PlanGrid {
  return {
    months: ["2026-12", "2027-01"],
    groups: [
      {
        jenis: "pengeluaran_rutin",
        platforms: [
          row("p-kos", "Kos", { "2026-12": manual }),
          row("p-listrik", "Listrik", {}),
          row("p-cicil", "Cicilan", { "2026-12": { nominal: 700000, manualNominal: 200000, loanNominal: 500000, loanIds: ["l-1"], locked: false } }),
          row("p-lock", "Pinjaman", { "2026-12": { nominal: 500000, manualNominal: 0, loanNominal: 500000, loanIds: ["l-1"], locked: true } }),
          row("p-daily", "Biaya hidup", { "2026-12": { ...manual, nominal: 3000000 } }, { dailyLink: "expense" }),
        ],
      },
    ],
    tabungan: { total: 0, cells: {}, status: {} },
    summary: [],
  } as unknown as PlanGrid;
}

let requests: { method: string; path: string; body: unknown }[] = [];
let livingGets = 0;
beforeEach(() => {
  livingGets = 0;
  resetMockState();
  requests = [];
  server.use(
    http.get("*/api/plans/grid", () => HttpResponse.json(grid())),
    http.put("*/api/plans/cell", () => HttpResponse.json(manual)),
  );
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    if (request.method === "GET") {
      if (new URL(request.url).pathname === "/api/living-cost") livingGets += 1;
      return;
    }
    const text = await request.clone().text();
    requests.push({ method: request.method, path: new URL(request.url).pathname, body: text ? JSON.parse(text) : null });
  });
});

const open = async (user: ReturnType<typeof userEvent.setup>, name: RegExp) => {
  await user.click(await screen.findByRole("button", { name }));
};
const puts = () => requests.filter((r) => r.path === "/api/plans/cell");

describe("inline plan cell editing", () => {
  it("empty cell: typing and Enter sends the nominal without catatan", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await open(user, /^Listrik, Desember 2026/);
    await user.type(screen.getByRole("textbox", { name: "Rencana Listrik, Desember 2026" }), "1500000{Enter}");
    await waitFor(() => expect(puts()).toHaveLength(1));
    expect(puts()[0].body).toEqual({ platformId: "p-listrik", bulan: "2026-12", nominal: 1500000 });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole("textbox")).not.toBeInTheDocument());
  });

  it("Enter then blur while the save is in flight sends a single request", async () => {
    let release: () => void = () => {};
    const gate = new Promise<void>((resolve) => (release = resolve));
    server.use(http.put("*/api/plans/cell", async () => {
      await gate;
      return HttpResponse.json(manual);
    }));
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await open(user, /^Listrik, Desember 2026/);
    await user.type(screen.getByRole("textbox"), "1500000{Enter}");
    await user.click(document.body);
    release();
    await waitFor(() => expect(screen.queryByRole("textbox")).not.toBeInTheDocument());
    expect(puts()).toHaveLength(1);
  });

  it("Esc cancels without a request", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await open(user, /^Listrik, Desember 2026/);
    await user.type(screen.getByRole("textbox"), "900000{Escape}");
    await waitFor(() => expect(screen.queryByRole("textbox")).not.toBeInTheDocument());
    expect(requests).toHaveLength(0);
  });

  it("clearing a manual cell and pressing Enter sends nominal 0", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await open(user, /^Kos, Desember 2026/);
    const input = screen.getByRole("textbox", { name: "Rencana Kos, Desember 2026" });
    expect(input).toHaveValue("1.500.000");
    await user.clear(input);
    await user.keyboard("{Enter}");
    await waitFor(() => expect(puts()[0]?.body).toEqual({ platformId: "p-kos", bulan: "2026-12", nominal: 0 }));
  });

  it("blur ignores an unchanged value and saves a changed one", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await open(user, /^Kos, Desember 2026/);
    await user.click(screen.getByRole("textbox"));
    await user.tab();
    await waitFor(() => expect(screen.queryByRole("textbox")).not.toBeInTheDocument());
    expect(requests).toHaveLength(0);

    await open(user, /^Kos, Desember 2026/);
    await user.clear(screen.getByRole("textbox"));
    await user.type(screen.getByRole("textbox"), "1600000");
    await user.tab();
    await waitFor(() => expect(puts()[0]?.body).toEqual({ platformId: "p-kos", bulan: "2026-12", nominal: 1600000 }));
  });

  it("rejects a negative value inline and sends nothing", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await open(user, /^Listrik, Desember 2026/);
    await user.type(screen.getByRole("textbox"), "-5{Enter}");
    expect(await screen.findByRole("alert")).toHaveTextContent("Nominal tidak valid");
    expect(screen.getByRole("textbox")).toHaveAttribute("aria-invalid", "true");
    expect(requests).toHaveLength(0);
  });

  it("keeps the editor open with the server error and the typed value", async () => {
    const user = userEvent.setup();
    server.use(
      http.put("*/api/plans/cell", () =>
        HttpResponse.json({ status: 422, code: "MONTH_BEFORE_START", detail: "Bulan ini sebelum awal rencana." }, { status: 422, headers: { "Content-Type": "application/problem+json" } }),
      ),
    );
    renderWithClient(<RencanaView />);
    await open(user, /^Listrik, Desember 2026/);
    await user.type(screen.getByRole("textbox"), "123000{Enter}");
    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(screen.getByRole("textbox")).toHaveValue("123.000");
  });

  it("a cell with loan items still opens the sheet", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await open(user, /^Cicilan, Desember 2026/);
    expect(await screen.findByRole("dialog")).toBeInTheDocument();
    expect(screen.queryByRole("textbox", { name: /^Rencana Cicilan/ })).not.toBeInTheDocument();
  });

  it("a locked cell has no edit button", async () => {
    renderWithClient(<RencanaView />);
    expect(await screen.findByRole("img", { name: /^Pinjaman, Desember 2026.*dikunci oleh pinjaman/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /^Pinjaman, Desember 2026/ })).not.toBeInTheDocument();
  });

  it("a daily budget row opens the daily modal, not an inline editor", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await open(user, /^Biaya hidup, Desember 2026/);
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByRole("button", { name: "Ubah rencana" })).toBeInTheDocument();
    expect(screen.queryByRole("textbox", { name: /^Rencana Biaya hidup/ })).not.toBeInTheDocument();
  });

  it("refetches living-cost after an inline edit", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await waitFor(() => expect(livingGets).toBe(1));
    await open(user, /^Listrik, Desember 2026/);
    await user.type(screen.getByRole("textbox"), "1500000{Enter}");
    await waitFor(() => expect(livingGets).toBe(2));
  });

  it("does not request living-cost before settings have loaded", async () => {
    let release: () => void = () => {};
    const gate = new Promise<void>((r) => (release = r));
    server.use(
      http.get("*/api/settings", async () => {
        await gate;
        return HttpResponse.json(state.settings);
      }),
    );
    renderWithClient(<RencanaView />);
    await new Promise((r) => setTimeout(r, 100));
    expect(livingGets).toBe(0);
    release();
    await waitFor(() => expect(livingGets).toBe(1));
  });
});
