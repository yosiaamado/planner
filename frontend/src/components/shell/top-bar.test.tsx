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
  it("leaves page navigation to the bottom bar", () => {
    renderWithClient(<TopBar />);
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Summary" })).not.toBeInTheDocument();
    expect(screen.getByRole("group", { name: "Mode aplikasi" })).toBeInTheDocument();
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
