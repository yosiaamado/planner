import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState, state } from "@/mocks/handlers/state";
import { renderWithClient } from "@/test/render";
import { RencanaView } from "./rencana-view";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams("from=2026-12&to=2027-02"),
}));

beforeEach(() => {
  resetMockState();
  state.dashboard.today = "2026-12-29";
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-29T09:00:00+07:00"));
});
afterEach(() => vi.useRealTimers());

describe("balance adjustment row", () => {
  it("sits above Pemasukan and shifts the plan's balance after saving", async () => {
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    const row = await screen.findByRole("row", { name: /^Penyesuaian saldo/ });
    const rows = screen.getAllByRole("row");
    expect(rows.indexOf(row)).toBe(rows.findIndex((r) => r.textContent === "Pemasukan") - 1);
    const saldo = () => within(screen.getByRole("row", { name: /^Saldo utama/ })).getAllByRole("cell").map((c) => c.textContent);
    const before = saldo();

    // After payday (the 25th) an adjustment belongs to January's budget.
    await user.click(await within(row).findByRole("button", { name: "Sesuaikan saldo Januari 2027" }));
    const dialog = await screen.findByRole("dialog", { name: "Sesuaikan saldo" });
    await user.type(await within(dialog).findByLabelText("Saldo nyata"), "1234567");
    const save = within(dialog).getByRole("button", { name: "Simpan penyesuaian" });
    await waitFor(() => expect(save).toBeEnabled());
    await user.click(save);

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    await waitFor(() => expect(saldo()[1]).not.toBe(before[1]));
    expect(saldo()[0]).toBe(before[0]);
    expect(saldo()[2]).not.toBe(before[2]);
    expect(screen.getByRole("button", { name: "Sesuaikan saldo Januari 2027" })).toHaveTextContent(/Rp/);
  });
});
