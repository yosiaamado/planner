import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { DataTable } from "./data-table";

const callbacks: ResizeObserverCallback[] = [];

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
});
afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const columns = [
  { id: "a", header: "Bulan", cell: (r: { a: string }) => r.a },
  { id: "b", header: "Masuk", align: "right" as const, cell: (r: { a: string }) => r.a },
];

describe("DataTable scroll affordance", () => {
  it("shows an edge fade only while columns are hidden to the right", () => {
    vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(400);
    vi.spyOn(HTMLElement.prototype, "scrollWidth", "get").mockReturnValue(900);
    const { container } = render(<DataTable caption="Tabel" rows={[{ a: "Des" }]} rowKey={(r) => r.a} columns={columns} mobileTitle={(r) => r.a} />);
    act(() => callbacks.forEach((cb) => cb([], {} as ResizeObserver)));
    expect(container.querySelector("[aria-hidden].bg-gradient-to-l")).toBeInTheDocument();
    expect(screen.getByRole("region", { name: /geser untuk melihat kolom lain/ })).toHaveAttribute("tabindex", "0");
  });

  it("shows no fade when the table fits", () => {
    vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(900);
    vi.spyOn(HTMLElement.prototype, "scrollWidth", "get").mockReturnValue(900);
    const { container } = render(<DataTable caption="Tabel" rows={[{ a: "Des" }]} rowKey={(r) => r.a} columns={columns} mobileTitle={(r) => r.a} />);
    act(() => callbacks.forEach((cb) => cb([], {} as ResizeObserver)));
    expect(container.querySelector(".bg-gradient-to-l")).toBeNull();
  });
});
