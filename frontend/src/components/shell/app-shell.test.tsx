import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetBootMode, setStoredMode } from "@/lib/app-mode";
import { renderWithClient } from "@/test/render";
import { AppShell } from "./app-shell";

const replace = vi.fn();
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace, push: vi.fn() }),
  usePathname: () => "/",
}));
vi.mock("recharts", () => import("@/test/recharts-stub"));

beforeEach(() => {
  localStorage.clear();
  sessionStorage.clear();
  resetBootMode();
  replace.mockClear();
});

describe("AppShell", () => {
  it("sends a first load at / to /daily when daily was the last mode", () => {
    setStoredMode("daily");
    renderWithClient(<AppShell>page</AppShell>);
    expect(replace).toHaveBeenCalledExactlyOnceWith("/daily");
  });

  it("stays on / when planner was the last mode", () => {
    renderWithClient(<AppShell>page</AppShell>);
    expect(replace).not.toHaveBeenCalled();
  });
});
