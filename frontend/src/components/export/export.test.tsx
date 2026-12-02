import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { chooseMonth, chooseOption } from "@/test/pickers";
import { renderWithClient } from "@/test/render";
import { ExportView } from "./export-view";

describe("ExportView", () => {
  it("links to the three exports", () => {
    renderWithClient(<ExportView />);
    expect(screen.getByRole("link", { name: /^Unduh CSV$/ })).toHaveAttribute("href", "/api/export/transactions.csv");
    expect(screen.getByRole("link", { name: "Unduh CSV penyesuaian saldo" })).toHaveAttribute("href", "/api/export/balance-adjustments.csv");
    expect(screen.getByRole("link", { name: /Unduh Excel/ })).toHaveAttribute("href", "/api/export/workbook.xlsx?mode=proyeksi");
    expect(screen.getByRole("link", { name: /Unduh cadangan/ })).toHaveAttribute("href", "/api/export/backup.json");
  });

  it("adds the budget-month range and the mode to the links", async () => {
    const user = userEvent.setup();
    renderWithClient(<ExportView />);
    await chooseMonth(user, screen.getByLabelText("Dari bulan anggaran"), "2026-12");
    await chooseMonth(user, screen.getByLabelText("Sampai bulan anggaran"), "2027-03");
    await chooseOption(user, screen.getByLabelText("Mode perhitungan"), "Rencana");
    expect(screen.getByRole("link", { name: /^Unduh CSV$/ })).toHaveAttribute("href", "/api/export/transactions.csv?from=2026-12&to=2027-03");
    expect(screen.getByRole("link", { name: "Unduh CSV penyesuaian saldo" })).toHaveAttribute("href", "/api/export/balance-adjustments.csv?from=2026-12&to=2027-03");
    expect(screen.getByRole("link", { name: /Unduh Excel/ })).toHaveAttribute("href", "/api/export/workbook.xlsx?mode=rencana");
  });

  it("disables the CSV link for an inverted range", async () => {
    const user = userEvent.setup();
    renderWithClient(<ExportView />);
    await chooseMonth(user, screen.getByLabelText("Dari bulan anggaran"), "2027-05");
    await chooseMonth(user, screen.getByLabelText("Sampai bulan anggaran"), "2027-01");
    expect(screen.getByText("Bulan awal tidak boleh setelah bulan akhir.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /^Unduh CSV$/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Unduh CSV penyesuaian saldo" })).not.toBeInTheDocument();
  });

  it("clears a chosen month back to unbounded", async () => {
    const user = userEvent.setup();
    renderWithClient(<ExportView />);
    const from = screen.getByLabelText("Dari bulan anggaran");
    await chooseMonth(user, from, "2026-12");
    expect(screen.getByRole("link", { name: /^Unduh CSV$/ })).toHaveAttribute("href", "/api/export/transactions.csv?from=2026-12");
    await user.click(from);
    await user.click(screen.getByRole("button", { name: "Hapus pilihan" }));
    expect(from).toHaveTextContent("Semua");
    expect(screen.getByRole("link", { name: /^Unduh CSV$/ })).toHaveAttribute("href", "/api/export/transactions.csv");
  });
});
