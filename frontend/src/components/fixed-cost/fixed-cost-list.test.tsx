import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState, state } from "@/mocks/handlers/state";
import { renderWithClient } from "@/test/render";
import { FixedCostList } from "./fixed-cost-list";

const planned = (name: string, bulan: string) => {
  const id = state.platforms.find((p) => p.name === name)?.id;
  return state.planCells.find((c) => c.platformId === id && c.bulan === bulan)?.manual ?? 0;
};

beforeEach(() => {
  resetMockState();
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-01T03:00:00+07:00"));
});

describe("Biaya tetap", () => {
  it("adds a cost and fills the plan for later months", async () => {
    const user = userEvent.setup();
    renderWithClient(<FixedCostList />);
    await user.click(await screen.findByRole("button", { name: "Tambah biaya tetap" }));
    const dialog = await screen.findByRole("dialog");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    expect(await within(dialog).findByText("Nama wajib diisi.")).toBeInTheDocument();
    await user.type(within(dialog).getByLabelText("Nama"), "Internet");
    await user.type(within(dialog).getByLabelText("Nominal per bulan"), "350000");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    expect(await screen.findByText("Internet")).toBeInTheDocument();
    expect(planned("Internet", "2026-12")).toBe(350000);
    expect(planned("Internet", "2030-01")).toBe(350000);
  });

  it("keeps the plan on a rename and replaces it only when a new amount is given", async () => {
    const user = userEvent.setup();
    renderWithClient(<FixedCostList />);
    const before = planned("Kos", "2027-01");
    expect(before).toBeGreaterThan(0);
    await user.click(await screen.findByRole("button", { name: "Ubah Kos" }));
    let dialog = await screen.findByRole("dialog");
    await user.type(within(dialog).getByLabelText("Nama"), "an");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    await screen.findByText("Kosan");
    expect(planned("Kosan", "2027-01")).toBe(before);

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    await user.click(screen.getByRole("button", { name: "Ubah Kosan" }));
    dialog = await screen.findByRole("dialog");
    await user.type(within(dialog).getByLabelText(/^Nominal baru/), "2500000");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(planned("Kosan", "2027-01")).toBe(2500000));
  });
});
