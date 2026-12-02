import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PlanGrid } from "@/lib/api/plans";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { RencanaView } from "./rencana-view";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams("from=2026-12&to=2027-01"),
}));

function grid(): PlanGrid {
  return {
    months: ["2026-12", "2027-01"],
    groups: [{ jenis: "pengeluaran_rutin", platforms: [] }],
    tabungan: { total: 1000000, cells: { "2026-12": { nominal: 1000000 } }, status: {} },
    summary: [],
  } as unknown as PlanGrid;
}

let requests: { method: string; path: string; body: unknown }[] = [];
beforeEach(() => {
  resetMockState();
  requests = [];
  server.use(
    http.get("*/api/plans/grid", () => HttpResponse.json(grid())),
    http.put("*/api/savings/plan", async ({ request }) => HttpResponse.json(await request.json())),
    http.post("*/api/savings/plan/fill", () => HttpResponse.json({ updated: 2, skipped: 0 })),
  );
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    if (request.method === "GET") return;
    const text = await request.clone().text();
    requests.push({ method: request.method, path: new URL(request.url).pathname, body: text ? JSON.parse(text) : null });
  });
});

const puts = () => requests.filter((r) => r.path === "/api/savings/plan");

describe("savings plan row", () => {
  it("Enter on an empty month sends PUT /api/savings/plan with bulan and nominal, no dialog", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Tabungan, Januari 2027: kosong/ }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await user.type(screen.getByRole("textbox", { name: "Rencana Tabungan, Januari 2027" }), "750000{Enter}");
    await waitFor(() => expect(puts()[0]?.body).toEqual({ bulan: "2027-01", nominal: 750000 }));
    await waitFor(() => expect(screen.queryByRole("textbox")).not.toBeInTheDocument());
  });

  it("clearing an existing plan sends nominal 0", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Tabungan, Desember 2026: Rp1\.000\.000/ }));
    const input = screen.getByRole("textbox", { name: "Rencana Tabungan, Desember 2026" });
    expect(input).toHaveValue("1.000.000");
    await user.clear(input);
    await user.keyboard("{Enter}");
    await waitFor(() => expect(puts()[0]?.body).toEqual({ bulan: "2026-12", nominal: 0 }));
  });

  it("Esc cancels without a request and a server error keeps the editor open", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Tabungan, Januari 2027: kosong/ }));
    await user.type(screen.getByRole("textbox"), "5000{Escape}");
    await waitFor(() => expect(screen.queryByRole("textbox")).not.toBeInTheDocument());
    expect(requests).toHaveLength(0);

    server.use(http.put("*/api/savings/plan", () => HttpResponse.json({ status: 422, code: "MONTH_BEFORE_START", detail: "Bulan ini sebelum awal rencana." }, { status: 422, headers: { "Content-Type": "application/problem+json" } })));
    await user.click(screen.getByRole("button", { name: /^Tabungan, Januari 2027: kosong/ }));
    await user.type(screen.getByRole("textbox"), "5000{Enter}");
    expect(await screen.findByRole("alert")).toHaveTextContent("Bulan ini sebelum awal rencana.");
    expect(screen.getByRole("textbox")).toHaveValue("5.000");
  });

  it("starting a second editor while the first save is pending keeps the second open", async () => {
    const user = userEvent.setup();
    let release: () => void = () => {};
    const gate = new Promise<void>((r) => (release = r));
    server.use(
      http.put("*/api/savings/plan", async ({ request }) => {
        await gate;
        return HttpResponse.json(await request.json());
      }),
    );
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Tabungan, Januari 2027: kosong/ }));
    await user.type(screen.getByRole("textbox", { name: "Rencana Tabungan, Januari 2027" }), "500000{Enter}");
    await user.click(screen.getByRole("button", { name: /^Tabungan, Desember 2026: Rp1.000.000/ }));
    const dec = screen.getByRole("textbox", { name: "Rencana Tabungan, Desember 2026" });
    await user.type(dec, "9");
    release();
    await waitFor(() => expect(screen.queryByRole("textbox", { name: "Rencana Tabungan, Januari 2027" })).not.toBeInTheDocument());
    expect(screen.getByRole("textbox", { name: "Rencana Tabungan, Desember 2026" })).toHaveValue("10.000.009");
  });

  it("a failed save in one month still shows its error while another editor is open", async () => {
    const user = userEvent.setup();
    let release: () => void = () => {};
    const gate = new Promise<void>((r) => (release = r));
    server.use(
      http.put("*/api/savings/plan", async () => {
        await gate;
        return HttpResponse.json({ status: 422, code: "MONTH_BEFORE_START", detail: "Bulan ini sebelum awal rencana." }, { status: 422, headers: { "Content-Type": "application/problem+json" } });
      }),
    );
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: /^Tabungan, Januari 2027: kosong/ }));
    await user.type(screen.getByRole("textbox", { name: "Rencana Tabungan, Januari 2027" }), "500000{Enter}");
    await user.click(screen.getByRole("button", { name: /^Tabungan, Desember 2026: Rp1.000.000/ }));
    release();
    expect(await screen.findByRole("alert")).toHaveTextContent("Bulan ini sebelum awal rencana.");
    expect(screen.getByRole("textbox", { name: "Rencana Tabungan, Januari 2027" })).toHaveValue("500.000");
    expect(screen.getByRole("textbox", { name: "Rencana Tabungan, Desember 2026" })).toBeInTheDocument();
  });

  it("Isi beberapa bulan still opens the fill sheet", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: "Isi beberapa bulan" }));
    const dialog = await screen.findByRole("dialog");
    await user.type(within(dialog).getByLabelText("Nominal per bulan"), "500000");
    await user.click(within(dialog).getByRole("button", { name: "Isi rencana" }));
    await waitFor(() => expect(requests.find((r) => r.path === "/api/savings/plan/fill")?.body).toEqual({ from: "2026-12", to: "2027-01", nominal: 500000, onlyEmpty: false }));
  });
});
