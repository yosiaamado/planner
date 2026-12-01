"use client";

import { usePathname, useRouter } from "next/navigation";
import { useEffect, useSyncExternalStore } from "react";

export type AppMode = "planner" | "daily";

const MODE_KEY = "dp-app-mode";
const REDIRECTED_KEY = "dp-mode-redirected";
const SHARED_PATHS = ["/pengaturan"];
const listeners = new Set<() => void>();

export function getStoredMode(): AppMode {
  try {
    return window.localStorage.getItem(MODE_KEY) === "daily" ? "daily" : "planner";
  } catch {
    return "planner";
  }
}

// Read during render, which precedes every effect: an effect elsewhere in the tree may overwrite the stored mode
// (useAppMode at "/") before useModeRedirect's own effect runs.
let bootMode: AppMode | null = null;

function captureBootMode(): void {
  if (bootMode === null && typeof window !== "undefined") bootMode = getStoredMode();
}

export function resetBootMode(): void {
  bootMode = null;
}

export function setStoredMode(mode: AppMode): void {
  if (getStoredMode() === mode) return;
  try {
    window.localStorage.setItem(MODE_KEY, mode);
  } catch {
    return;
  }
  listeners.forEach((l) => l());
}

export function modeForPath(pathname: string): AppMode {
  return pathname === "/daily" || pathname.startsWith("/daily/") ? "daily" : "planner";
}

function isSharedPath(pathname: string): boolean {
  return SHARED_PATHS.some((p) => pathname === p || pathname.startsWith(p + "/"));
}

function subscribe(onChange: () => void) {
  listeners.add(onChange);
  window.addEventListener("storage", onChange);
  return () => {
    listeners.delete(onChange);
    window.removeEventListener("storage", onChange);
  };
}

/** Mode follows the path; pages both modes use (Pengaturan) keep whichever mode the user came from. */
export function useAppMode(): AppMode {
  captureBootMode();
  const pathname = usePathname();
  const stored = useSyncExternalStore(subscribe, getStoredMode, () => "planner" as AppMode);
  const shared = isSharedPath(pathname);
  const mode = shared ? stored : modeForPath(pathname);

  useEffect(() => {
    if (!shared) setStoredMode(mode);
  }, [shared, mode]);

  return mode;
}

/** Reopening the app at "/" lands in Daily Budget if that was the last mode — once per tab, so "/" stays reachable. */
export function useModeRedirect(): void {
  captureBootMode();
  const pathname = usePathname();
  const router = useRouter();

  useEffect(() => {
    let done = false;
    try {
      done = window.sessionStorage.getItem(REDIRECTED_KEY) === "1";
      window.sessionStorage.setItem(REDIRECTED_KEY, "1");
    } catch {
      return;
    }
    if (done) return;
    if (pathname === "/" && (bootMode ?? getStoredMode()) === "daily") router.replace("/daily");
  }, [pathname, router]);
}
