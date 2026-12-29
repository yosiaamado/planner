import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { renderWithClient } from "@/test/render";
import { BottomNav } from "./bottom-nav";
import { MORE_NAV } from "./nav-items";

vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn(), replace: vi.fn() }), usePathname: () => "/simulasi" }));

const original = window.matchMedia;
afterEach(() => {
  window.matchMedia = original;
});

function withMouse() {
  window.matchMedia = ((q: string) => ({ ...original(q), matches: q.includes("hover") || original(q).matches })) as typeof window.matchMedia;
}

describe("BottomNav", () => {
  it("keeps Lainnya a link to its page on touch screens", () => {
    renderWithClient(<BottomNav />);
    expect(screen.getByRole("link", { name: "Lainnya" })).toHaveAttribute("href", "/lainnya");
  });

  it("opens the Lainnya menu on hover, keeps it on click and closes it after leaving", async () => {
    withMouse();
    const user = userEvent.setup();
    renderWithClient(<BottomNav />);
    const button = screen.getByRole("button", { name: "Lainnya" });
    await user.hover(button);
    for (const item of MORE_NAV) expect(await screen.findByRole("link", { name: new RegExp(`^${item.label}`) })).toHaveAttribute("href", item.href);
    expect(screen.getByRole("link", { name: /^Simulasi/ })).toHaveAttribute("aria-current", "page");
    await user.click(button);
    expect(screen.getByRole("link", { name: /^Pinjaman/ })).toBeInTheDocument();
    await user.unhover(button);
    await waitFor(() => expect(screen.queryByRole("link", { name: /^Pinjaman/ })).not.toBeInTheDocument());
  });

  it("opens from the keyboard and moves focus into the menu", async () => {
    withMouse();
    const user = userEvent.setup();
    renderWithClient(<BottomNav />);
    screen.getByRole("button", { name: "Lainnya" }).focus();
    await user.keyboard("{Enter}");
    await waitFor(() => expect(screen.getByRole("link", { name: /^Pinjaman/ })).toHaveFocus());
    await user.keyboard("{Escape}");
    await waitFor(() => expect(screen.getByRole("button", { name: "Lainnya" })).toHaveFocus());
  });
});
