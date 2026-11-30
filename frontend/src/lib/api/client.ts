import { ApiError, problemToError } from "./errors";

export const CACHE_EVENT = "api-cache-state";
export const clientState = { lastResponseFromCache: null as string | null };

type Init = Omit<RequestInit, "body"> & { json?: unknown };

function clearSwCache() {
  if (typeof navigator !== "undefined" && "serviceWorker" in navigator) {
    navigator.serviceWorker.controller?.postMessage({ type: "CLEAR_API_CACHE" });
  }
}

export function redirectToLogin() {
  if (typeof window === "undefined") return;
  if (window.location.pathname.startsWith("/login")) return;
  const next = window.location.pathname + window.location.search;
  // Hard navigation on purpose: drops in-memory query cache of the expired session.
  window.location.href = new URL(`/login?next=${encodeURIComponent(next)}`, window.location.origin).toString();
}

export async function apiFetch<T>(path: string, init: Init = {}): Promise<T> {
  const method = (init.method ?? "GET").toUpperCase();
  if (method !== "GET" && typeof navigator !== "undefined" && navigator.onLine === false) {
    throw new ApiError({ status: 0, code: "OFFLINE", detail: "Anda sedang offline." });
  }
  const { json, ...rest } = init;
  const headers = new Headers(rest.headers);
  headers.set("Accept", "application/json");
  if (json !== undefined) headers.set("Content-Type", "application/json");

  const res = await fetch(path, {
    ...rest,
    method,
    headers,
    credentials: "same-origin",
    body: json !== undefined ? JSON.stringify(json) : undefined,
  });

  if (method === "GET") {
    const stamp = res.headers.get("x-sw-cached-at");
    if (stamp !== clientState.lastResponseFromCache) {
      clientState.lastResponseFromCache = stamp;
      if (typeof window !== "undefined") window.dispatchEvent(new Event(CACHE_EVENT));
    }
  }

  if (!res.ok) {
    let body: unknown = null;
    try {
      body = await res.json();
    } catch {
      body = null;
    }
    const err = problemToError(res.status, body);
    if (res.status === 401 && path !== "/api/auth/login") {
      clearSwCache();
      redirectToLogin();
    }
    throw err;
  }

  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}
