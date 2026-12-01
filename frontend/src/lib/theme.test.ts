import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { THEME_INIT_SCRIPT, THEME_KEY, applyTheme, getStoredTheme, nextTheme, setTheme } from "./theme";

const root = document.documentElement;

beforeEach(() => {
  localStorage.clear();
  root.removeAttribute("data-theme");
});
afterEach(() => root.removeAttribute("data-theme"));

describe("theme", () => {
  it("applies a dark choice to <html data-theme>", () => {
    applyTheme("dark");
    expect(root).toHaveAttribute("data-theme", "dark");
  });

  it("system removes the attribute so the media query decides", () => {
    applyTheme("light");
    applyTheme("system");
    expect(root).not.toHaveAttribute("data-theme");
  });

  it("cycles Sistem, Terang, Gelap, then back to Sistem", () => {
    expect(nextTheme("system")).toBe("light");
    expect(nextTheme("light")).toBe("dark");
    expect(nextTheme("dark")).toBe("system");
  });

  it("persists the choice under dp-theme and ignores garbage", () => {
    setTheme("dark");
    expect(localStorage.getItem(THEME_KEY)).toBe("dark");
    expect(getStoredTheme()).toBe("dark");
    localStorage.setItem(THEME_KEY, "neon");
    expect(getStoredTheme()).toBe("system");
  });

  it("the inline head script sets data-theme from storage before paint and leaves system alone", () => {
    localStorage.setItem(THEME_KEY, "light");
    new Function(THEME_INIT_SCRIPT)();
    expect(root).toHaveAttribute("data-theme", "light");
    root.removeAttribute("data-theme");
    localStorage.setItem(THEME_KEY, "system");
    new Function(THEME_INIT_SCRIPT)();
    expect(root).not.toHaveAttribute("data-theme");
  });
});
