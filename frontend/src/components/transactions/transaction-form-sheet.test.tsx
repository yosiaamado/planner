import { fireEvent, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { toast } from "sonner";
import { TransactionFormSheet } from "./transaction-form-sheet";

vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn() } }));

let posted: unknown[] = [];

beforeEach(() => {
  resetMockState();
  posted = [];
  server.use(
    http.post("*/api/transactions", async ({ request }) => {
      const body = await request.json();
      posted.push(body);
      return HttpResponse.json(
        {
          transaction: { id: "t-1", tanggal: "2026-12-28", bulanAnggaran: "2027-01", platformId: "p-gaji", platformName: "Gaji", jenis: "pemasukan", nominal: 9000000, keterangan: null, createdAt: "", updatedAt: "" },
          bill: null,
        },
        { status: 201 },
      );
    }),
  );
});

afterEach(() => {
  Object.defineProperty(navigator, "onLine", { configurable: true, value: true });
});

async function openForm(onSaved = vi.fn()) {
  renderWithClient(<TransactionFormSheet open onOpenChange={() => {}} onSaved={onSaved} />);
  const platform = await screen.findByLabelText("Platform");
  return { platform, onSaved, user: userEvent.setup() };
}

describe("TransactionFormSheet", () => {
  it("pre-fills bulan anggaran with Januari 2027 for Gaji on 28 Des", async () => {
    const { platform, user } = await openForm();
    await user.selectOptions(platform, "Gaji");
    fireEvent.change(screen.getByLabelText("Tanggal"), { target: { value: "2026-12-28" } });
    expect(screen.getByLabelText("Bulan anggaran")).toHaveDisplayValue("Januari 2027");
    fireEvent.change(screen.getByLabelText("Tanggal"), { target: { value: "2026-12-24" } });
    expect(screen.getByLabelText("Bulan anggaran")).toHaveDisplayValue("Desember 2026");
  });

  it("names the platform and month when the bill becomes lunas", async () => {
    server.use(
      http.post("*/api/transactions", () =>
        HttpResponse.json(
          {
            transaction: { id: "t-9", tanggal: "2026-12-10", bulanAnggaran: "2026-12", platformId: "p-paylater-a", platformName: "Paylater A", jenis: "cicilan_utang", nominal: 1000, keterangan: null, createdAt: "", updatedAt: "" },
            bill: { platformId: "p-paylater-a", platformName: "Paylater A", jenis: "cicilan_utang", bulan: "2026-12", rencana: 1000, realisasi: 1000, sisa: 0, lebih: 0, status: "lunas", manualLunas: null },
          },
          { status: 201 },
        ),
      ),
    );
    const { platform, user, onSaved } = await openForm();
    await user.selectOptions(platform, "Paylater A");
    await user.type(screen.getByLabelText("Nominal"), "1000");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(onSaved).toHaveBeenCalled());
    expect(toast.success).toHaveBeenCalledWith(expect.any(String), { description: "Tagihan Paylater A Desember 2026 lunas" });
  });

  it("blocks nominal 0 and sends no request", async () => {
    const { platform, user } = await openForm();
    await user.selectOptions(platform, "Paylater A");
    await user.type(screen.getByLabelText("Nominal"), "0");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByText("Nominal harus lebih dari 0.")).toBeInTheDocument();
    expect(screen.getByLabelText("Nominal")).toHaveFocus();
    expect(posted).toHaveLength(0);
  });

  it("submits a body that matches the contract and reports back", async () => {
    const { platform, user, onSaved } = await openForm();
    await user.selectOptions(platform, "Gaji");
    fireEvent.change(screen.getByLabelText("Tanggal"), { target: { value: "2026-12-28" } });
    await user.type(screen.getByLabelText("Nominal"), "9000000");
    expect(screen.getByLabelText("Nominal")).toHaveValue("9.000.000");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(onSaved).toHaveBeenCalled());
    expect(posted).toEqual([{ tanggal: "2026-12-28", platformId: "p-gaji", nominal: 9000000, bulanAnggaran: "2027-01" }]);
  });

  it("keeps the typed values and shows server field errors", async () => {
    server.use(
      http.post("*/api/transactions", () =>
        HttpResponse.json(
          { status: 400, code: "VALIDATION_FAILED", detail: "Periksa kembali isian Anda.", errors: { nominal: ["Nominal harus lebih dari 0."] } },
          { status: 400, headers: { "Content-Type": "application/problem+json" } },
        ),
      ),
    );
    const { platform, user } = await openForm();
    await user.selectOptions(platform, "Paylater A");
    await user.type(screen.getByLabelText("Nominal"), "5");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByText("Nominal harus lebih dari 0.")).toBeInTheDocument();
    expect(screen.getByLabelText("Nominal")).toHaveValue("5");
  });

  it("offline: shows an error, sends no request", async () => {
    const { platform, user } = await openForm();
    await user.selectOptions(platform, "Paylater A");
    await user.type(screen.getByLabelText("Nominal"), "1000");
    Object.defineProperty(navigator, "onLine", { configurable: true, value: false });
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Anda sedang offline");
    expect(posted).toHaveLength(0);
  });
});
