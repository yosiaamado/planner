import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { toLoan, makeStoredLoans } from "@/mocks/fixtures-loans";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { chooseOption } from "@/test/pickers";
import { renderWithClient } from "@/test/render";
import { LoanFormSheet } from "./loan-form-sheet";

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn() }) }));

let posts: { method: string; url: string; body: unknown }[] = [];
beforeEach(() => {
  resetMockState();
  posts = [];
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    if (request.url.includes("/api/loans") && request.method !== "GET") posts.push({ method: request.method, url: request.url, body: await request.clone().json() });
  });
});

async function open(loan?: ReturnType<typeof toLoan>) {
  const user = userEvent.setup();
  renderWithClient(<LoanFormSheet open onOpenChange={() => {}} loan={loan} />);
  const cair = await screen.findByLabelText("Platform pencairan");
  await user.click(cair);
  await screen.findByRole("option", { name: "THR" });
  await user.keyboard("{Escape}");
  return { user, dialog: screen.getByRole("dialog") };
}

async function fillPribadi(user: ReturnType<typeof userEvent.setup>, jadwal: string) {
  await user.click(screen.getByLabelText("Pribadi"));
  await user.type(screen.getByLabelText("Nama pinjaman"), "Pinjam ke teman");
  await user.type(screen.getByLabelText("Dana cair"), "3000000");
  await user.type(screen.getByLabelText("Total harus dikembalikan"), "3600000");
  await user.type(screen.getByLabelText("Nominal pembayaran 1"), jadwal);
  await chooseOption(user, screen.getByLabelText("Platform pencairan"), "THR");
  await chooseOption(user, screen.getByLabelText("Platform cicilan"), "Paylater A");
}

describe("LoanFormSheet", () => {
  it("blocks a pribadi jadwal whose sum differs from totalKembali and shows the difference", async () => {
    const { user } = await open();
    await fillPribadi(user, "3000000");
    expect(screen.getByRole("status")).toHaveTextContent("selisih -Rp600.000");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByText("Total jadwal harus sama dengan total kembali.")).toBeInTheDocument();
    expect(posts).toHaveLength(0);
  });

  it("submits a pribadi loan body that matches the contract", async () => {
    const { user } = await open();
    await fillPribadi(user, "3600000");
    await chooseOption(user, screen.getByLabelText("Status awal"), "Aktif");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(posts).toHaveLength(1));
    const body = posts[0].body as Record<string, unknown>;
    expect(body).toMatchObject({
      tipe: "pribadi", nama: "Pinjam ke teman", cair: 3000000, totalKembali: 3600000, platformCairId: "p-thr", platformCicilanId: "p-paylater-a", status: "aktif",
    });
    expect(body.jadwalKembali).toEqual([{ bulan: expect.stringMatching(/^\d{4}-\d{2}$/), nominal: 3600000 }]);
  });

  it("blocks cair greater than pokok for an institusi loan", async () => {
    const { user } = await open();
    await user.type(screen.getByLabelText("Nama pinjaman"), "Bank");
    await user.type(screen.getByLabelText("Pokok pinjaman"), "1000000");
    await user.type(screen.getByLabelText("Dana cair"), "2000000");
    await user.type(screen.getByLabelText("Cicilan per bulan"), "100000");
    await chooseOption(user, screen.getByLabelText("Platform pencairan"), "THR");
    await chooseOption(user, screen.getByLabelText("Platform cicilan"), "Paylater A");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByText("Dana cair tidak boleh lebih besar dari pokok.")).toBeInTheDocument();
    expect(posts).toHaveLength(0);
  });

  it("shows biaya, potongan and bunga from the response after saving an institusi loan", async () => {
    server.use(http.post("*/api/loans", () => HttpResponse.json(toLoan(makeStoredLoans()[0]), { status: 201 })));
    const { user } = await open();
    await user.type(screen.getByLabelText("Nama pinjaman"), "Pinjaman 15 jt");
    await user.type(screen.getByLabelText("Pokok pinjaman"), "16000000");
    await user.type(screen.getByLabelText("Dana cair"), "15000000");
    await user.type(screen.getByLabelText("Cicilan per bulan"), "1500000");
    await chooseOption(user, screen.getByLabelText("Platform pencairan"), "Cair Pinjaman 15 jt");
    await chooseOption(user, screen.getByLabelText("Platform cicilan"), "Pinjaman 15 jt");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    const dialog = await screen.findByRole("dialog");
    expect(await within(dialog).findByText("Rp3.000.000")).toBeInTheDocument();
    expect(within(dialog).getByText("Rp1.000.000")).toBeInTheDocument();
    expect(within(dialog).getByText("2,92%/bulan")).toBeInTheDocument();
    expect(posts[0].body).toMatchObject({ tipe: "institusi", pokok: 16000000, cair: 15000000, cicilan: 1500000, tenorBulan: 12, status: "rencana" });
  });

  it("maps PLATFORM_JENIS_MISMATCH to the platform field and keeps the input", async () => {
    server.use(http.post("*/api/loans", () => HttpResponse.json({ status: 422, code: "PLATFORM_JENIS_MISMATCH", detail: "x" }, { status: 422, headers: { "Content-Type": "application/problem+json" } })));
    const { user } = await open();
    await user.type(screen.getByLabelText("Nama pinjaman"), "Bank");
    await user.type(screen.getByLabelText("Pokok pinjaman"), "1000000");
    await user.type(screen.getByLabelText("Dana cair"), "900000");
    await user.type(screen.getByLabelText("Cicilan per bulan"), "100000");
    await chooseOption(user, screen.getByLabelText("Platform pencairan"), "THR");
    await chooseOption(user, screen.getByLabelText("Platform cicilan"), "Paylater A");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByText(/Jenis platform tidak sesuai/)).toBeInTheDocument();
    expect(screen.getByLabelText("Nama pinjaman")).toHaveValue("Bank");
  });

  it("edit mode locks the tipe and sends PUT without status", async () => {
    const { user } = await open(toLoan(makeStoredLoans()[0]));
    expect(screen.getByLabelText("Institusi")).toBeDisabled();
    expect(screen.queryByLabelText("Status awal")).not.toBeInTheDocument();
    const tenor = screen.getByLabelText("Tenor (bulan)");
    await user.clear(tenor);
    await user.type(tenor, "10");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(posts).toHaveLength(1));
    expect(posts[0].method).toBe("PUT");
    expect(posts[0].url).toMatch(/\/api\/loans\/l-1$/);
    expect(posts[0].body).toMatchObject({ tipe: "institusi", tenorBulan: 10 });
    expect(posts[0].body).not.toHaveProperty("status");
  });
});
