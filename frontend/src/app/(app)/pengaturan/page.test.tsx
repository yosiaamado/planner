import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { renderWithClient } from "@/test/render";
import PengaturanPage from "./page";

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn() }) }));

beforeEach(() => {
  resetMockState();
  localStorage.clear();
  document.documentElement.removeAttribute("data-theme");
});

describe("Pengaturan page", () => {
  it("offers the theme setting and applies the chosen mode", async () => {
    renderWithClient(<PengaturanPage />);
    expect(screen.getByRole("heading", { name: "Tampilan" })).toBeInTheDocument();
    await userEvent.click(screen.getByRole("radio", { name: "Gelap" }));
    expect(document.documentElement).toHaveAttribute("data-theme", "dark");
    expect(localStorage.getItem("dp-theme")).toBe("dark");
  });
});
