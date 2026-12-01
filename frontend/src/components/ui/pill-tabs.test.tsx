import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { PillTabs } from "./pill-tabs";

const items = [
  { href: "/", label: "Dashboard", active: false },
  { href: "/rencana", label: "Rencana", active: true },
  { href: "/summary", label: "Summary", active: false },
];

describe("PillTabs", () => {
  it("marks only the current route with aria-current=page", () => {
    render(<PillTabs items={items} label="Navigasi utama" />);
    expect(screen.getByRole("navigation", { name: "Navigasi utama" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Rencana" })).toHaveAttribute("aria-current", "page");
    expect(screen.getByRole("link", { name: "Dashboard" })).not.toHaveAttribute("aria-current");
    expect(screen.getByRole("link", { name: "Summary" })).not.toHaveAttribute("aria-current");
  });

  it("renders no current page when none is active", () => {
    render(<PillTabs items={items.map((i) => ({ ...i, active: false }))} label="Navigasi utama" variant="dock" />);
    expect(screen.queryByRole("link", { current: "page" })).not.toBeInTheDocument();
  });
});

describe("PillTabs indicator", () => {
  const callbacks: ResizeObserverCallback[] = [];
  const offsets = { Dashboard: 0, Rencana: 100, Summary: 220 } as Record<string, number>;
  const widths = { Dashboard: 90, Rencana: 110, Summary: 100 } as Record<string, number>;
  const labelOf = (el: HTMLElement) => el.textContent ?? "";

  beforeEach(() => {
    callbacks.length = 0;
    vi.stubGlobal(
      "ResizeObserver",
      class {
        constructor(cb: ResizeObserverCallback) {
          callbacks.push(cb);
        }
        observe() {}
        unobserve() {}
        disconnect() {}
      },
    );
    vi.spyOn(HTMLElement.prototype, "offsetLeft", "get").mockImplementation(function (this: HTMLElement) {
      return offsets[labelOf(this)] ?? 0;
    });
    vi.spyOn(HTMLElement.prototype, "offsetWidth", "get").mockImplementation(function (this: HTMLElement) {
      return widths[labelOf(this)] ?? 0;
    });
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  const indicator = (c: HTMLElement) => c.querySelector<HTMLElement>("li[aria-hidden]");
  const fire = () => act(() => callbacks.forEach((cb) => cb([], {} as ResizeObserver)));

  it("sits on the active item and stays on it after a re-measure and a route change", () => {
    const { container, rerender } = render(<PillTabs items={items} label="Navigasi utama" />);
    fire();
    expect(indicator(container)).toHaveStyle({ transform: "translate(100px, 0px)", width: "110px" });

    fire();
    expect(indicator(container)).toHaveStyle({ transform: "translate(100px, 0px)", width: "110px" });

    rerender(<PillTabs items={items.map((i) => ({ ...i, active: i.label === "Summary" }))} label="Navigasi utama" />);
    fire();
    expect(indicator(container)).toHaveStyle({ transform: "translate(220px, 0px)", width: "100px" });
  });
});
