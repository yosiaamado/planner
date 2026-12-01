import { act, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AnimatedNumber } from "./animated-number";

const format = (n: number) => `${Math.round(n)} unit`;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["requestAnimationFrame", "cancelAnimationFrame", "performance", "setTimeout", "clearTimeout"] });
  vi.spyOn(window, "matchMedia").mockImplementation(
    (q) => ({ matches: false, media: q, onchange: null, addEventListener() {}, removeEventListener() {}, addListener() {}, removeListener() {}, dispatchEvent: () => false }) as MediaQueryList,
  );
});
afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe("AnimatedNumber without reduced motion", () => {
  it("counts up from 0 while exposing only the final value to assistive tech, then ends on it", () => {
    const { container } = render(<AnimatedNumber value={1000} format={format} />);
    expect(screen.getByText("1000 unit", { selector: ".sr-only" })).toBeInTheDocument();
    expect(container.querySelector("[aria-hidden]")).toHaveTextContent("0 unit");

    act(() => void vi.advanceTimersByTime(300));
    const mid = Number(/(\d+) unit/.exec(container.querySelector("[aria-hidden]")?.textContent ?? "")?.[1]);
    expect(mid).toBeGreaterThan(0);
    expect(mid).toBeLessThan(1000);

    act(() => void vi.advanceTimersByTime(1200));
    expect(container).toHaveTextContent("1000 unit");
    expect(container.querySelector("[aria-hidden]")).toBeNull();
  });

  it("tweens from the previous value instead of restarting at 0", () => {
    const { container, rerender } = render(<AnimatedNumber value={1000} format={format} />);
    act(() => void vi.advanceTimersByTime(1200));
    rerender(<AnimatedNumber value={2000} format={format} />);
    act(() => void vi.advanceTimersByTime(100));
    const now = Number(/(\d+) unit/.exec(container.querySelector("[aria-hidden]")?.textContent ?? "")?.[1]);
    expect(now).toBeGreaterThanOrEqual(1000);
    act(() => void vi.advanceTimersByTime(600));
    expect(container).toHaveTextContent("2000 unit");
  });
});
