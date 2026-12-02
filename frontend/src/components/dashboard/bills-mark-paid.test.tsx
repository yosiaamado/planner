import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { DashboardView } from "./dashboard-view";

vi.mock("recharts", () => import("@/test/recharts-stub"));

let bodies: { method: string; path: string; body: unknown }[] = [];
beforeEach(() => {
  resetMockState();
  bodies = [];
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    if (request.method === "GET") return;
    const text = await request.clone().text();
    bodies.push({ method: request.method, path: new URL(request.url).pathname, body: text ? JSON.parse(text) : null });
  });
});

function problem(status: number, code: string, detail: string) {
  return HttpResponse.json({ status, code, detail }, { status, headers: { "Content-Type": "application/problem+json" } });
}

describe("tandai lunas", () => {
  it("marks a bill lunas after confirmation with the optional catatan, then undoes it", async () => {
    const user = userEvent.setup();
    renderWithClient(<DashboardView />);
    await user.click(await screen.findByRole("checkbox", { name: "Tandai lunas Kos" }));
    const dialog = await screen.findByRole("dialog");
    expect(bodies).toHaveLength(0);
    await user.type(within(dialog).getByLabelText("Catatan (opsional)"), "Bayar tunai");
    await user.click(within(dialog).getByRole("button", { name: "Ya, tandai lunas" }));
    await waitFor(() => expect(bodies[0]).toMatchObject({ method: "POST", path: "/api/bills/mark-paid", body: { platformId: "p-kos", bulan: "2026-12", catatan: "Bayar tunai" } }));
    await waitFor(() => expect(screen.queryByRole("checkbox", { name: "Tandai lunas Kos" })).not.toBeInTheDocument());

    await user.click(await screen.findByRole("button", { name: /Sudah lunas \(1\)/ }));
    expect(await screen.findByText("Ditandai manual")).toBeInTheDocument();
    expect(screen.getByText("Bayar tunai")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Batalkan tanda lunas Kos" }));
    await waitFor(() => expect(bodies.at(-1)).toMatchObject({ method: "DELETE", path: "/api/bills/mark-paid/adj-1" }));
    expect(await screen.findByRole("checkbox", { name: "Tandai lunas Kos" })).toBeInTheDocument();
  });

  it("omits catatan when left empty", async () => {
    const user = userEvent.setup();
    renderWithClient(<DashboardView />);
    await user.click(await screen.findByRole("checkbox", { name: "Tandai lunas Kos" }));
    await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Ya, tandai lunas" }));
    await waitFor(() => expect(bodies[0].body).toEqual({ platformId: "p-kos", bulan: "2026-12" }));
  });

  it.each([
    ["ADJUSTMENT_EXISTS", 409, "sudah ditandai lunas"],
    ["NO_BILL", 422, "Tidak ada rencana tagihan"],
    ["ADJUSTMENT_FUTURE_MONTH", 422, "belum berjalan"],
  ])("keeps the sheet open and explains %s", async (code, status, text) => {
    server.use(http.post("*/api/bills/mark-paid", () => problem(status, code, "server")));
    const user = userEvent.setup();
    renderWithClient(<DashboardView />);
    await user.click(await screen.findByRole("checkbox", { name: "Tandai lunas Kos" }));
    const dialog = await screen.findByRole("dialog");
    await user.click(within(dialog).getByRole("button", { name: "Ya, tandai lunas" }));
    expect(await within(dialog).findByRole("alert")).toHaveTextContent(text);
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });
});
