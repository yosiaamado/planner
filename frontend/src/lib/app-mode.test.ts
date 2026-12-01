import { renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { getStoredMode, modeForPath, resetBootMode, setStoredMode, useAppMode, useModeRedirect } from "./app-mode";

const replace = vi.fn();
let pathname = "/";
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  usePathname: () => pathname,
}));

beforeEach(() => {
  localStorage.clear();
  resetBootMode();
  sessionStorage.clear();
  replace.mockClear();
  pathname = "/";
});

describe("app mode", () => {
  it("derives the mode from the path", () => {
    expect(modeForPath("/daily")).toBe("daily");
    expect(modeForPath("/daily/ringkasan")).toBe("daily");
    expect(modeForPath("/dailyx")).toBe("planner");
    expect(modeForPath("/rencana")).toBe("planner");
  });

  it("stores daily when a /daily page is visited", () => {
    pathname = "/daily/kategori";
    const { result } = renderHook(() => useAppMode());
    expect(result.current).toBe("daily");
    expect(getStoredMode()).toBe("daily");
  });

  it("keeps the remembered mode on the shared Pengaturan page", () => {
    setStoredMode("daily");
    pathname = "/pengaturan";
    const { result } = renderHook(() => useAppMode());
    expect(result.current).toBe("daily");
    expect(getStoredMode()).toBe("daily");
  });

  it("redirects / to /daily once per tab when daily was last used", () => {
    setStoredMode("daily");
    renderHook(() => useModeRedirect());
    expect(replace).toHaveBeenCalledExactlyOnceWith("/daily");
    renderHook(() => useModeRedirect());
    expect(replace).toHaveBeenCalledTimes(1);
  });

  it("does not redirect for planner, other paths, or when '/' is opened later in the tab", () => {
    renderHook(() => useModeRedirect());
    pathname = "/rencana";
    setStoredMode("daily");
    renderHook(() => useModeRedirect());
    expect(replace).not.toHaveBeenCalled();
  });

  it("redirects even when useAppMode's effect overwrites the stored mode before the redirect effect runs", () => {
    setStoredMode("daily");
    renderHook(() => {
      useAppMode();
      useModeRedirect();
    });
    expect(getStoredMode()).toBe("planner");
    expect(replace).toHaveBeenCalledExactlyOnceWith("/daily");
  });
});
