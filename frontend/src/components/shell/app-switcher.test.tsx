import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { getStoredMode, setStoredMode } from "@/lib/app-mode";
import { BottomNav } from "./bottom-nav";
import { TopBar } from "./top-bar";
import { renderWithClient } from "@/test/render";
import { AppSwitcher } from "./app-switcher";

const push = vi.fn();
let pathname = "/";
vi.mock("next/navigation", () => ({
  useRouter: () => ({ push, replace: vi.fn() }),
  usePathname: () => pathname,
}));

beforeEach(() => {
  localStorage.clear();
  push.mockClear();
  pathname = "/";
});

describe("AppSwitcher", () => {
  it("shows the current mode as pressed and navigates to /daily on Daily Budget", async () => {
    const user = userEvent.setup();
    render(<AppSwitcher />);
    expect(screen.getByRole("group", { name: "Mode aplikasi" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Debt Planner" })).toHaveAttribute("aria-pressed", "true");
    await user.click(screen.getByRole("button", { name: "Daily Budget" }));
    expect(push).toHaveBeenCalledWith("/daily");
    expect(getStoredMode()).toBe("daily");
  });

  it("goes back to / from Daily Budget and ignores a click on the current mode", async () => {
    const user = userEvent.setup();
    pathname = "/daily";
    render(<AppSwitcher />);
    expect(screen.getByRole("button", { name: "Daily Budget" })).toHaveAttribute("aria-pressed", "true");
    await user.click(screen.getByRole("button", { name: "Daily Budget" }));
    expect(push).not.toHaveBeenCalled();
    await user.click(screen.getByRole("button", { name: "Debt Planner" }));
    expect(push).toHaveBeenCalledWith("/");
    expect(getStoredMode()).toBe("planner");
  });
});

describe("mode-aware nav", () => {
  it("shows the daily tabs in the top bar and dock, without Lainnya", () => {
    pathname = "/daily/ringkasan";
    renderWithClient(
      <>
        <TopBar />
        <BottomNav />
      </>,
    );
    expect(screen.getAllByRole("link", { name: "Hari ini" })).toHaveLength(2);
    for (const link of screen.getAllByRole("link", { name: "Ringkasan" })) expect(link).toHaveAttribute("aria-current", "page");
    for (const link of screen.getAllByRole("link", { name: "Hari ini" })) expect(link).not.toHaveAttribute("aria-current");
    expect(screen.queryByRole("button", { name: /Lainnya/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Dashboard" })).not.toBeInTheDocument();
  });

  it("keeps the daily nav on Pengaturan when daily was the last mode, planner nav otherwise", () => {
    pathname = "/pengaturan";
    setStoredMode("daily");
    const { unmount } = renderWithClient(<BottomNav />);
    expect(screen.getByRole("link", { name: "Pengaturan" })).toHaveAttribute("aria-current", "page");
    expect(screen.getByRole("link", { name: "Kategori" })).toBeInTheDocument();
    unmount();
    act(() => setStoredMode("planner"));
    renderWithClient(<BottomNav />);
    expect(screen.getByRole("link", { name: "Dashboard" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Kategori" })).not.toBeInTheDocument();
  });
});
