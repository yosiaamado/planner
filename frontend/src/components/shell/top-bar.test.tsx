import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { describe, expect, it, vi } from "vitest";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { TopBar } from "./top-bar";

const replace = vi.fn();
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace, push: vi.fn() }),
  usePathname: () => "/summary",
}));

describe("TopBar", () => {
  it("marks the current page and opens the Lainnya menu, closing on Escape", async () => {
    const user = userEvent.setup();
    renderWithClient(<TopBar />);
    expect(screen.getByRole("link", { name: "Summary" })).toHaveAttribute("aria-current", "page");
    await user.click(screen.getByRole("button", { name: /Lainnya/ }));
    expect(screen.getByRole("link", { name: /Pinjaman/ })).toBeInTheDocument();
    await user.keyboard("{Escape}");
    expect(screen.queryByRole("link", { name: /Pinjaman/ })).not.toBeInTheDocument();
  });

  it("offers per-device logout", async () => {
    let called = false;
    server.use(
      http.post("*/api/auth/logout", () => {
        called = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    renderWithClient(<TopBar />);
    await userEvent.setup().click(screen.getByRole("button", { name: "Keluar dari perangkat ini" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/login"));
    expect(called).toBe(true);
  });

  it("keeps theme and logout out of the phone-width bar so it cannot overflow sideways", () => {
    renderWithClient(<TopBar />);
    const hidden = screen.getAllByTestId("topbar-secondary");
    expect(hidden).toHaveLength(2);
    for (const el of hidden) expect(el).toHaveClass("hidden");
    expect(hidden[1]).toContainElement(screen.getByRole("button", { name: "Keluar dari perangkat ini" }));
  });
});
