// The build id in the registration URL makes every deploy a new worker, and activate drops the old version's caches.
const VERSION = new URL(self.location.href).searchParams.get("v") || "dev";
const STATIC_CACHE = `planner-static-${VERSION}`;
const PAGE_CACHE = `planner-pages-${VERSION}`;
const API_CACHE = `planner-api-${VERSION}`;
const PAGES = ["/", "/offline"];
const ASSETS = ["/manifest.webmanifest", "/icons/icon-192.png", "/icons/icon-512.png", "/icons/icon.svg"];
const API_TIMEOUT_MS = 4000;
const API_MAX_AGE_MS = 7 * 24 * 60 * 60 * 1000;

async function precache(url, cacheName) {
  try {
    // A redirect (e.g. "/" -> "/login" while signed out) must never be cached as the page.
    const res = await fetch(url, { redirect: "manual" });
    if (res.ok) await (await caches.open(cacheName)).put(url, res);
  } catch {
    /* offline during install: runtime caching fills the gap */
  }
}

self.addEventListener("install", (event) => {
  event.waitUntil(
    Promise.all([...PAGES.map((u) => precache(u, PAGE_CACHE)), ...ASSETS.map((u) => precache(u, STATIC_CACHE))]).then(() => self.skipWaiting()),
  );
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((keys) => Promise.all(keys.filter((k) => ![STATIC_CACHE, PAGE_CACHE, API_CACHE].includes(k)).map((k) => caches.delete(k))))
      .then(() => self.clients.claim()),
  );
});

self.addEventListener("message", (event) => {
  if (event.data && event.data.type === "CLEAR_API_CACHE") {
    event.waitUntil(Promise.all([caches.delete(API_CACHE), caches.delete(PAGE_CACHE)]));
  }
});

function withTimeout(promise, ms) {
  return new Promise((resolve, reject) => {
    const t = setTimeout(() => reject(new Error("timeout")), ms);
    promise.then(
      (v) => {
        clearTimeout(t);
        resolve(v);
      },
      (e) => {
        clearTimeout(t);
        reject(e);
      },
    );
  });
}

async function stamp(res) {
  const headers = new Headers(res.headers);
  headers.set("x-sw-cached-at", new Date().toISOString());
  return new Response(await res.blob(), { status: res.status, statusText: res.statusText, headers });
}

async function apiNetworkFirst(request) {
  const cache = await caches.open(API_CACHE);
  try {
    const res = await withTimeout(fetch(request), API_TIMEOUT_MS);
    if (res.status === 401) {
      await Promise.all([caches.delete(API_CACHE), caches.delete(PAGE_CACHE)]);
      return res;
    }
    if (res.ok) cache.put(request, await stamp(res.clone()));
    return res;
  } catch {
    const cached = await cache.match(request);
    if (cached) {
      const age = Date.now() - Date.parse(cached.headers.get("x-sw-cached-at") || "");
      if (age <= API_MAX_AGE_MS) return cached;
      await cache.delete(request);
    }
    return new Response(
      JSON.stringify({ type: "/errors/offline", title: "Offline", status: 503, detail: "Anda sedang offline dan data ini belum tersimpan.", code: "OFFLINE_NO_CACHE" }),
      { status: 503, headers: { "Content-Type": "application/problem+json" } },
    );
  }
}

async function pageNetworkFirst(request) {
  const cache = await caches.open(PAGE_CACHE);
  try {
    const res = await fetch(request);
    if (res.ok && !res.redirected) cache.put(request, res.clone());
    return res;
  } catch {
    return (await cache.match(request, { ignoreSearch: true })) || (await cache.match("/")) || (await cache.match("/offline")) || Response.error();
  }
}

async function staticCacheFirst(request) {
  const cache = await caches.open(STATIC_CACHE);
  const hit = await cache.match(request);
  if (hit) return hit;
  const res = await fetch(request);
  if (res.ok) cache.put(request, res.clone());
  return res;
}

self.addEventListener("fetch", (event) => {
  const { request } = event;
  if (request.method !== "GET") return;
  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;

  if (url.pathname.startsWith("/api/")) {
    if (url.pathname.startsWith("/api/auth/") || url.pathname.startsWith("/api/export/")) return;
    event.respondWith(apiNetworkFirst(request));
    return;
  }
  if (request.mode === "navigate") {
    event.respondWith(pageNetworkFirst(request));
    return;
  }
  if (url.pathname.startsWith("/_next/static/") || url.pathname.startsWith("/icons/") || url.pathname === "/manifest.webmanifest") {
    event.respondWith(staticCacheFirst(request));
  }
});
