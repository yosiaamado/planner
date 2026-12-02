import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { chooseDate, chooseMonth } from "@/test/pickers";
import { renderWithClient } from "@/test/render";
import { SettingsForm } from "./settings-form";

let puts: unknown[] = [];
beforeEach(() => {
  resetMockState();
  puts = [];
  server.use(
    http.put("*/api/settings", async ({ request }) => {
      const body = await request.json();
      puts.push(body);
      return HttpResponse.json({ ...(body as object), timezone: "Asia/Jakarta", mataUang: "IDR" });
    }),
  );
});

describe("SettingsForm", () => {
  it("loads values and sends a body without timezone/mataUang, allowing a negative saldo awal", async () => {
    const user = userEvent.setup();
    renderWithClient(<SettingsForm />);
    const saldo = await screen.findByLabelText("Saldo awal");
    expect(saldo).toHaveValue("2.100.000");
    await user.clear(saldo);
    await user.type(saldo, "-500000");
    expect(saldo).toHaveValue("-500.000");
    await user.click(screen.getByRole("button", { name: "Simpan pengaturan" }));
    await waitFor(() => expect(puts).toHaveLength(1));
    expect(puts[0]).toEqual({
      saldoAwal: -500000,
      tanggalSaldoAwal: "2026-11-30",
      bulanMulaiRencana: "2026-12",
      gajiDefault: 9000000,
      tanggalBatasGaji: 25,
      targetTabunganPerBulan: 3000000,
      bufferMinimum: 500000,
      saldoAwalTabungan: 0,
    });
  });

  it("sends the saldo awal tabungan field", async () => {
    const user = userEvent.setup();
    renderWithClient(<SettingsForm />);
    const field = await screen.findByLabelText("Saldo awal tabungan");
    expect(field).toHaveValue("0");
    await user.clear(field);
    await user.type(field, "2000000");
    await user.click(screen.getByRole("button", { name: "Simpan pengaturan" }));
    await waitFor(() => expect(puts).toHaveLength(1));
    expect(puts[0]).toMatchObject({ saldoAwalTabungan: 2000000 });
  });

  it("blocks tanggal batas gaji outside 1..28 without a request", async () => {
    const user = userEvent.setup();
    renderWithClient(<SettingsForm />);
    const batas = await screen.findByLabelText("Tanggal batas gaji");
    await user.clear(batas);
    await user.type(batas, "29");
    await user.click(screen.getByRole("button", { name: "Simpan pengaturan" }));
    expect(await screen.findByText("Tanggal batas gaji harus 1 sampai 28.")).toBeInTheDocument();
    expect(puts).toHaveLength(0);
  });

  it("sends the dates picked in the month and date pickers", async () => {
    const user = userEvent.setup();
    renderWithClient(<SettingsForm />);
    const bulan = await screen.findByLabelText("Bulan mulai rencana");
    expect(bulan).toHaveTextContent("Desember 2026");
    await chooseMonth(user, bulan, "2027-02");
    expect(bulan).toHaveTextContent("Februari 2027");
    await chooseDate(user, screen.getByLabelText("Tanggal saldo awal"), "2026-11-15");
    await user.click(screen.getByRole("button", { name: "Simpan pengaturan" }));
    await waitFor(() => expect(puts).toHaveLength(1));
    expect(puts[0]).toMatchObject({ bulanMulaiRencana: "2027-02", tanggalSaldoAwal: "2026-11-15" });
  });

  it("keeps typed values and shows the server field error", async () => {
    const user = userEvent.setup();
    server.use(
      http.put("*/api/settings", () =>
        HttpResponse.json({ status: 400, code: "VALIDATION_FAILED", detail: "Periksa kembali isian Anda.", errors: { bufferMinimum: ["Buffer terlalu besar."] } }, { status: 400, headers: { "Content-Type": "application/problem+json" } }),
      ),
    );
    renderWithClient(<SettingsForm />);
    const buffer = await screen.findByLabelText("Buffer minimum");
    await user.clear(buffer);
    await user.type(buffer, "900");
    await user.click(screen.getByRole("button", { name: "Simpan pengaturan" }));
    expect(await screen.findByText("Buffer terlalu besar.")).toBeInTheDocument();
    expect(buffer).toHaveValue("900");
  });
});
