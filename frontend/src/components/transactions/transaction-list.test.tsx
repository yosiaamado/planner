import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { MONTH_NAMES_ID } from "@/lib/month";
import { chooseOption } from "@/test/pickers";
import { dailyMock, resetDailyMock } from "@/mocks/handlers/daily";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { TransactionList } from "./transaction-list";

const replace = vi.fn();
let search = "";
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  useSearchParams: () => new URLSearchParams(search),
}));

let urls: string[] = [];
beforeEach(() => {
  resetMockState();
  resetDailyMock();
  dailyMock.entries = [];
  replace.mockClear();
  search = "";
  urls = [];
  server.events.removeAllListeners();
  server.events.on("request:start", ({ request }) => {
    if (request.url.includes("/api/transactions")) urls.push(`${request.method} ${request.url}`);
  });
});

describe("TransactionList", () => {
  it("lists transactions newest first with signed amounts and the range", async () => {
    renderWithClient(<TransactionList />);
    expect(await screen.findByText("+Rp9.000.000")).toBeInTheDocument();
    expect(screen.getAllByText("-Rp2.000.000")).toHaveLength(2);
    expect(screen.getByText("Menampilkan 1–6 dari 6 transaksi")).toBeInTheDocument();
    expect(screen.getByText("Anggaran Desember 2026")).toBeInTheDocument();
  });

  it("filters by platform through the query and offers to clear in the filtered-empty state", async () => {
    const user = userEvent.setup();
    renderWithClient(<TransactionList />);
    await screen.findByText("+Rp9.000.000");
    await chooseOption(user, screen.getByLabelText("Platform"), "Gaji");
    await chooseOption(user, screen.getByLabelText("Jenis"), "Cicilan utang");
    expect(await screen.findByText("Tidak ada transaksi yang cocok")).toBeInTheDocument();
    expect(urls.some((u) => u.includes("platformId=p-gaji") && u.includes("jenis=cicilan_utang"))).toBe(true);
    expect(replace).toHaveBeenLastCalledWith("/catat?platformId=p-gaji&jenis=cicilan_utang", { scroll: false });
    await user.click(screen.getAllByRole("button", { name: "Hapus filter" })[0]);
    expect(await screen.findByText("+Rp9.000.000")).toBeInTheDocument();
  });

  it("debounces the keterangan search into the q param", async () => {
    const user = userEvent.setup();
    renderWithClient(<TransactionList />);
    await screen.findByText("+Rp9.000.000");
    await user.type(screen.getByLabelText("Cari keterangan"), "makan");
    await waitFor(() => expect(urls.some((u) => u.includes("q=makan"))).toBe(true));
    expect(urls.filter((u) => u.includes("q=")).every((u) => u.includes("q=makan"))).toBe(true);
    expect(await screen.findByText("Makan dan transport")).toBeInTheDocument();
  });

  it("keeps the month chosen while a search is still debouncing", async () => {
    const user = userEvent.setup();
    renderWithClient(<TransactionList />);
    await screen.findByText("+Rp9.000.000");
    await user.type(screen.getByLabelText("Cari keterangan"), "makan");
    const monthSelect = screen.getByLabelText("Bulan anggaran");
    await user.click(monthSelect);
    const option = (await screen.findAllByRole("option"))[1];
    const label = option.textContent!;
    const [name, year] = label.split(" ");
    const month = `${year}-${String(MONTH_NAMES_ID.indexOf(name as (typeof MONTH_NAMES_ID)[number]) + 1).padStart(2, "0")}`;
    await user.click(option);
    await waitFor(() => expect(replace).toHaveBeenLastCalledWith(`/catat?bulan=${month}&q=makan`, { scroll: false }));
    expect(monthSelect).toHaveTextContent(label);
    await waitFor(() => expect(urls.at(-1)).toMatch(new RegExp(`bulan=${month}.*q=makan|q=makan.*bulan=${month}`)));
  });

  it("shows the first-use empty state with a call to action when nothing exists", async () => {
    server.use(http.get("*/api/transactions", () => HttpResponse.json({ items: [], page: 1, pageSize: 50, total: 0 })));
    renderWithClient(<TransactionList />);
    expect(await screen.findByText("Belum ada transaksi")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Catat transaksi pertama" })).toBeInTheDocument();
  });

  it("edits a transaction with PUT and the prefilled values", async () => {
    const user = userEvent.setup();
    renderWithClient(<TransactionList />);
    await user.click(await screen.findByRole("button", { name: /Ubah transaksi Paylater A/ }));
    const dialog = await screen.findByRole("dialog");
    await waitFor(() => expect(within(dialog).getByLabelText("Nominal")).toHaveValue("2.000.000"));
    expect(within(dialog).getByLabelText("Platform")).toHaveTextContent("Paylater A");
    await user.clear(within(dialog).getByLabelText("Nominal"));
    await user.type(within(dialog).getByLabelText("Nominal"), "1500000");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(urls.some((u) => u.startsWith("PUT") && u.endsWith("/api/transactions/t-f3"))).toBe(true));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  });

  it("deletes only after confirmation and refreshes the list", async () => {
    const user = userEvent.setup();
    renderWithClient(<TransactionList />);
    await user.click(await screen.findByRole("button", { name: /Hapus transaksi Paylater B/ }));
    const dialog = await screen.findByRole("dialog");
    expect(urls.some((u) => u.startsWith("DELETE"))).toBe(false);
    await user.click(within(dialog).getByRole("button", { name: "Ya, hapus" }));
    await waitFor(() => expect(urls.some((u) => u.startsWith("DELETE") && u.endsWith("/api/transactions/t-f5"))).toBe(true));
    await waitFor(() => expect(screen.queryByRole("button", { name: /Hapus transaksi Paylater B/ })).not.toBeInTheDocument());
  });

  it("keeps the dialog and shows the error when delete fails", async () => {
    const user = userEvent.setup();
    server.use(http.delete("*/api/transactions/:id", () => HttpResponse.json({ status: 404, code: "NOT_FOUND", detail: "Transaksi tidak ditemukan." }, { status: 404, headers: { "Content-Type": "application/problem+json" } })));
    renderWithClient(<TransactionList />);
    await user.click(await screen.findByRole("button", { name: /Hapus transaksi Paylater B/ }));
    const dialog = await screen.findByRole("dialog");
    await user.click(within(dialog).getByRole("button", { name: "Ya, hapus" }));
    expect(await within(dialog).findByRole("alert")).toHaveTextContent("Transaksi tidak ditemukan.");
  });

  it("paginates with the next page request", async () => {
    server.use(
      http.get("*/api/transactions", ({ request }) => {
        const page = Number(new URL(request.url).searchParams.get("page"));
        return HttpResponse.json({ items: [{ id: `t-${page}`, tanggal: "2026-11-03", bulanAnggaran: "2026-11", platformId: "p-kos", platformName: `Kos hal ${page}`, jenis: "pengeluaran_rutin", nominal: 1000, keterangan: null, createdAt: "", updatedAt: "" }], page, pageSize: 50, total: 120 });
      }),
    );
    const user = userEvent.setup();
    renderWithClient(<TransactionList />);
    expect(await screen.findByText("Menampilkan 1–1 dari 120 transaksi")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Berikutnya" }));
    expect(await screen.findByText("Kos hal 2")).toBeInTheDocument();
    expect(replace).toHaveBeenLastCalledWith("/catat?page=2", { scroll: false });
  });

  it("shows an error with retry when loading fails", async () => {
    server.use(http.get("*/api/transactions", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<TransactionList />);
    expect(await screen.findByText("Transaksi belum bisa dimuat")).toBeInTheDocument();
  });
  it("marks daily rows and edits them through the daily sheet", async () => {
    const user = userEvent.setup();
    dailyMock.entries = [
      { id: "d-9", kind: "expense", tanggal: "2026-12-01", bulan: "2026-12", nominal: 45000, catatan: "Makan siang", categoryId: "c-makan", categoryName: "Makan", categoryIcon: "utensils", categoryWarna: "#F97316", platformId: "p-hidup", createdAt: "2026-12-01T12:00:00+07:00", updatedAt: "2026-12-01T12:00:00+07:00" },
    ];
    renderWithClient(<TransactionList />);
    expect(await screen.findByText("Daily · Makan")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Ubah transaksi Biaya hidup 1 Des 2026" }));
    expect(await screen.findByRole("heading", { name: "Ubah catatan" })).toBeInTheDocument();
    expect(screen.getByLabelText("Catatan")).toHaveValue("Makan siang");
  });

  it("has a Sesuaikan saldo button that opens the adjustment sheet", async () => {
    const user = userEvent.setup();
    renderWithClient(<TransactionList />);
    await user.click(await screen.findByRole("button", { name: "Sesuaikan saldo" }));
    expect(await screen.findByRole("dialog", { name: "Sesuaikan saldo" })).toBeInTheDocument();
  });
});
