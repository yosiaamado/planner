import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { renderWithClient } from "@/test/render";
import { CatatButton, CatatFab } from "./catat-fab";

let path = "/daily";
vi.mock("next/navigation", () => ({
  usePathname: () => path,
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));

describe("Catat quick add", () => {
  it("opens the daily quick add from the FAB in Daily Budget mode", async () => {
    path = "/daily/ringkasan";
    renderWithClient(<CatatFab />);
    await userEvent.click(screen.getByRole("button", { name: "Catat pengeluaran" }));
    expect(await screen.findByRole("group", { name: "Tombol angka" })).toBeInTheDocument();
  });

  it("opens the daily quick add from the top bar button in Daily Budget mode", async () => {
    path = "/daily";
    renderWithClient(<CatatButton />);
    await userEvent.click(screen.getByRole("button", { name: "Catat pengeluaran" }));
    expect(await screen.findByRole("heading", { name: "Catat pengeluaran" })).toBeInTheDocument();
  });

  it("still opens the transaction form in Debt Planner mode", async () => {
    path = "/rencana";
    renderWithClient(<CatatFab />);
    await userEvent.click(screen.getByRole("button", { name: "Catat transaksi" }));
    expect(await screen.findByRole("heading", { name: "Catat transaksi" })).toBeInTheDocument();
    expect(screen.queryByRole("group", { name: "Tombol angka" })).not.toBeInTheDocument();
  });
});
