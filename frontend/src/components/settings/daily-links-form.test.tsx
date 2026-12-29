import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetDailyReportsMock } from "@/mocks/handlers/daily-reports";
import { resetMockState, state } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { DailyLinksForm } from "./daily-links-form";

vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn() } }));

let putBody: unknown;
beforeEach(() => {
  resetMockState();
  // A second routine platform to switch to; fixed costs cannot be linked.
  state.platforms.find((p) => p.id === "p-kos")!.jenis = "pengeluaran_rutin";
  resetDailyReportsMock();
  putBody = undefined;
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    if (request.method === "PUT" && new URL(request.url).pathname === "/api/daily/links") putBody = await request.clone().json();
  });
});

async function openSelect(user: ReturnType<typeof userEvent.setup>, label: string) {
  const trigger = await screen.findByLabelText(label);
  await waitFor(() => expect(trigger).toHaveTextContent(/\S/));
  await user.click(trigger);
  return screen.findByRole("listbox");
}

describe("DailyLinksForm", () => {
  it("does not offer fixed costs for daily spending", async () => {
    resetMockState();
    const user = userEvent.setup();
    renderWithClient(<DailyLinksForm />);
    const expense = await openSelect(user, "Platform pengeluaran harian");
    expect(within(expense).getAllByRole("option").map((o) => o.textContent)).toEqual(["Biaya hidup"]);
  });

  it("offers only platforms of the matching jenis", async () => {
    const user = userEvent.setup();
    renderWithClient(<DailyLinksForm />);
    const expense = await openSelect(user, "Platform pengeluaran harian");
    expect(within(expense).getAllByRole("option").map((o) => o.textContent)).toEqual(["Kos", "Biaya hidup"]);
    await user.keyboard("{Escape}");
    const income = await openSelect(user, "Platform pemasukan harian");
    const names = within(income).getAllByRole("option").map((o) => o.textContent);
    expect(names).toEqual(expect.arrayContaining(["THR", "Pinjam ke teman"]));
    expect(names).not.toContain("Kos");
    expect(names).not.toContain("Paylater Lama");
  });

  it("asks before moving entries and then sends both ids", async () => {
    const user = userEvent.setup();
    server.use(
      http.get("*/api/daily/categories", () =>
        HttpResponse.json([
          { id: "c-1", kind: "expense", name: "Makan", icon: "utensils", warna: "#F97316", sortOrder: 1, isArchived: false, entryCount: 8 },
          { id: "c-2", kind: "expense", name: "Lainnya", icon: "circle-ellipsis", warna: "#94A3B8", sortOrder: 2, isArchived: true, entryCount: 4 },
          { id: "c-3", kind: "income", name: "Pemasukan", icon: "wallet", warna: "#22C55E", sortOrder: 1, isArchived: false, entryCount: 2 },
        ]),
      ),
    );
    renderWithClient(<DailyLinksForm />);
    const list = await openSelect(user, "Platform pengeluaran harian");
    await user.click(within(list).getByRole("option", { name: "Kos" }));
    await user.click(screen.getByRole("button", { name: "Simpan" }));

    const dialog = await screen.findByRole("dialog");
    expect(await within(dialog).findByText(/Pindahkan 12 catatan harian ke Kos\?/)).toBeInTheDocument();
    expect(within(dialog).getByText(/Realisasi bulan-bulan sebelumnya ikut pindah/)).toBeInTheDocument();
    expect(putBody).toBeUndefined();

    await user.click(within(dialog).getByRole("button", { name: "Pindahkan" }));
    await waitFor(() => expect(putBody).toEqual({ expensePlatformId: "p-kos", incomePlatformId: "p-thr" }));
  });

  it("keeps the old link when the user cancels the move", async () => {
    const user = userEvent.setup();
    renderWithClient(<DailyLinksForm />);
    const list = await openSelect(user, "Platform pengeluaran harian");
    await user.click(within(list).getByRole("option", { name: "Kos" }));
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await user.click(await within(await screen.findByRole("dialog")).findByRole("button", { name: "Batal" }));
    expect(putBody).toBeUndefined();
  });

  it("disables Simpan until something changed", async () => {
    renderWithClient(<DailyLinksForm />);
    expect(await screen.findByRole("button", { name: "Simpan" })).toBeDisabled();
  });

  it("shows the server error and keeps the selection", async () => {
    const user = userEvent.setup();
    server.use(
      http.put("*/api/daily/links", () => HttpResponse.json({ code: "PLATFORM_ARCHIVED", detail: "Platform diarsipkan." }, { status: 422 })),
    );
    renderWithClient(<DailyLinksForm />);
    const list = await openSelect(user, "Platform pengeluaran harian");
    await user.click(within(list).getByRole("option", { name: "Kos" }));
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await user.click(await within(await screen.findByRole("dialog")).findByRole("button", { name: "Pindahkan" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Platform diarsipkan.");
    expect(screen.getByLabelText("Platform pengeluaran harian")).toHaveTextContent("Kos");
  });

  it("shows an error with retry when the links fail to load", async () => {
    server.use(http.get("*/api/daily/links", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<DailyLinksForm />);
    expect(await screen.findByText(/Pengaturan Daily Budget belum bisa dimuat/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Coba lagi" })).toBeEnabled();
  });
});
