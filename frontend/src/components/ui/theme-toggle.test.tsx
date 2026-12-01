import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import { ThemeToggle } from "./theme-toggle";

beforeEach(() => {
  localStorage.clear();
  document.documentElement.removeAttribute("data-theme");
});

describe("ThemeToggle", () => {
  it("offers Sistem, Terang and Gelap with Sistem selected by default", () => {
    render(<ThemeToggle />);
    expect(screen.getByRole("radiogroup", { name: "Tema" })).toBeInTheDocument();
    expect(screen.getByRole("radio", { name: "Sistem" })).toBeChecked();
    expect(screen.getByRole("radio", { name: "Terang" })).not.toBeChecked();
    expect(screen.getByRole("radio", { name: "Gelap" })).not.toBeChecked();
  });

  it("selecting an option updates <html data-theme>, persists it and moves the checked state", async () => {
    const user = userEvent.setup();
    render(<ThemeToggle />);
    await user.click(screen.getByRole("radio", { name: "Gelap" }));
    expect(document.documentElement).toHaveAttribute("data-theme", "dark");
    expect(localStorage.getItem("dp-theme")).toBe("dark");
    expect(screen.getByRole("radio", { name: "Gelap" })).toBeChecked();
    await user.click(screen.getByRole("radio", { name: "Sistem" }));
    expect(document.documentElement).not.toHaveAttribute("data-theme");
  });

  it("arrow keys move the selection", async () => {
    const user = userEvent.setup();
    render(<ThemeToggle />);
    screen.getByRole("radio", { name: "Sistem" }).focus();
    await user.keyboard("{ArrowRight}");
    expect(document.documentElement).toHaveAttribute("data-theme", "light");
    expect(screen.getByRole("radio", { name: "Terang" })).toHaveFocus();
  });
});

describe("cross-tab sync", () => {
  it("applies and reflects a theme chosen in another tab", async () => {
    const { act } = await import("@testing-library/react");
    render(<ThemeToggle />);
    localStorage.setItem("dp-theme", "dark");
    act(() => {
      window.dispatchEvent(new StorageEvent("storage", { key: "dp-theme", newValue: "dark" }));
    });
    expect(document.documentElement).toHaveAttribute("data-theme", "dark");
    expect(screen.getByRole("radio", { name: "Gelap" })).toBeChecked();
  });

  it("keeps the theme-color tags in line with an explicit choice and restores them for system", async () => {
    document.head.innerHTML = '<meta name="theme-color" media="(prefers-color-scheme: light)" content="#f4f4f6"><meta name="theme-color" media="(prefers-color-scheme: dark)" content="#0a0a0b">';
    const { applyTheme } = await import("@/lib/theme");
    applyTheme("dark");
    const metas = [...document.querySelectorAll<HTMLMetaElement>('meta[name="theme-color"]')];
    expect(metas.every((m) => m.content === "#0a0a0b" && !m.hasAttribute("media"))).toBe(true);
    applyTheme("system");
    expect(metas.map((m) => m.content)).toEqual(["#f4f4f6", "#0a0a0b"]);
    expect(metas[0]).toHaveAttribute("media", "(prefers-color-scheme: light)");
  });
});

describe("THEME_INIT_SCRIPT", () => {
  it("sets data-theme and overrides theme-color before hydration, keeping the originals for later restore", async () => {
    document.head.innerHTML = '<meta name="theme-color" media="(prefers-color-scheme: light)" content="#f4f4f6">';
    localStorage.setItem("dp-theme", "dark");
    const { THEME_INIT_SCRIPT, applyTheme } = await import("@/lib/theme");
    new Function(THEME_INIT_SCRIPT)();
    const meta = document.querySelector<HTMLMetaElement>('meta[name="theme-color"]')!;
    expect(document.documentElement).toHaveAttribute("data-theme", "dark");
    expect(meta.content).toBe("#0a0a0b");
    expect(meta).not.toHaveAttribute("media");
    applyTheme("system");
    expect(meta.content).toBe("#f4f4f6");
    expect(meta).toHaveAttribute("media", "(prefers-color-scheme: light)");
  });
});
