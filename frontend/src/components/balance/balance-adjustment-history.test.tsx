import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import type { BalanceAdjustment } from "@/lib/api/balance-adjustments";
import { resetMockState, state } from "@/mocks/handlers/state";
import { renderWithClient } from "@/test/render";
import { BalanceAdjustmentHistory } from "./balance-adjustment-history";

const base: BalanceAdjustment = {
  id: "ba-1", tanggal: "2026-12-24", bulanAnggaran: "2026-12", saldoNyata: 11_550_000, saldoTercatat: 11_800_000, selisih: -250_000,
  catatan: "Cek ATM", createdAt: "2026-12-24T09:00:00+07:00", tercatatSaatIni: 11_800_000, perluDitinjau: false,
};

beforeEach(() => resetMockState());

describe("BalanceAdjustmentHistory", () => {
  it("renders nothing while there are no adjustments", async () => {
    const { container } = renderWithClient(<BalanceAdjustmentHistory />);
    await waitFor(() => expect(container).toBeEmptyDOMElement());
  });

  it("lists items, flags the one to review once, and deletes after confirmation", async () => {
    state.balanceAdjustments = [
      { ...base, id: "ba-2", tanggal: "2026-12-26", saldoNyata: 11_000_000, selisih: 100_000, catatan: null, perluDitinjau: true, tercatatSaatIni: 10_800_000 },
      base,
    ];
    const user = userEvent.setup();
    renderWithClient(<BalanceAdjustmentHistory />);
    expect(await screen.findByText("Cek ATM")).toBeInTheDocument();
    expect(screen.getAllByText("Perlu ditinjau")).toHaveLength(1);
    expect(screen.getByText("Transaksi sebelum tanggal ini berubah. Hapus lalu sesuaikan ulang.")).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Hapus penyesuaian 24 Des 2026" }));
    const dialog = await screen.findByRole("dialog", { name: "Hapus penyesuaian?" });
    expect(state.balanceAdjustments).toHaveLength(2);
    await user.click(within(dialog).getByRole("button", { name: "Ya, hapus" }));
    await waitFor(() => expect(state.balanceAdjustments.map((a) => a.id)).toEqual(["ba-2"]));
    await waitFor(() => expect(screen.queryByText("Cek ATM")).not.toBeInTheDocument());
  });
});
