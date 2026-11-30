import { readFileSync } from "node:fs";
import path from "node:path";
import { beforeEach, describe, expect, it, vi } from "vitest";

type Listener = (event: unknown) => void;

function loadWorker(search: string) {
  const store = new Map<string, Map<string, Response>>();
  const listeners = new Map<string, Listener>();
  const open = (name: string) => {
    if (!store.has(name)) store.set(name, new Map());
    const entries = store.get(name)!;
    return {
      put: async (req: Request | string, res: Response) => void entries.set(typeof req === "string" ? req : req.url, res),
      match: async (req: Request | string) => entries.get(typeof req === "string" ? req : req.url),
      delete: async (req: Request | string) => entries.delete(typeof req === "string" ? req : req.url),
    };
  };
  const caches = { open: async (n: string) => open(n), delete: async (n: string) => store.delete(n), keys: async () => [...store.keys()] };
  const self = {
    location: { href: `https://app.test/sw.js${search}`, origin: "https://app.test" },
    addEventListener: (type: string, fn: Listener) => void listeners.set(type, fn),
    skipWaiting: async () => {},
    clients: { claim: async () => {} },
  };
  const fetchMock = vi.fn();
  const code = readFileSync(path.resolve(__dirname, "../../public/sw.js"), "utf8");
  new Function("self", "caches", "fetch", code)(self, caches, fetchMock);
  return { store, listeners, fetchMock };
}

async function request(w: ReturnType<typeof loadWorker>, url: string) {
  let out: Promise<Response> | undefined;
  w.listeners.get("fetch")!({ request: new Request(url), respondWith: (p: Promise<Response>) => (out = p) });
  return out!;
}

const API = "https://app.test/api/dashboard";
let w: ReturnType<typeof loadWorker>;
beforeEach(() => {
  w = loadWorker("?v=build-42");
});

describe("service worker", () => {
  it("derives cache names from the build id in its URL", async () => {
    w.fetchMock.mockResolvedValue(new Response("{}", { status: 200 }));
    await request(w, API);
    expect([...w.store.keys()]).toEqual(["planner-api-build-42"]);
  });

  it("drops caches of other versions on activate", async () => {
    w.store.set("planner-static-build-41", new Map());
    w.store.set("planner-static-build-42", new Map());
    let done: Promise<unknown> | undefined;
    w.listeners.get("activate")!({ waitUntil: (p: Promise<unknown>) => (done = p) });
    await done;
    expect([...w.store.keys()]).toEqual(["planner-static-build-42"]);
  });

  it("wipes cached API data and pages when the API answers 401", async () => {
    w.fetchMock.mockResolvedValueOnce(new Response("{}", { status: 200 }));
    await request(w, API);
    w.store.set("planner-pages-build-42", new Map([["/", new Response("x")]]));
    w.fetchMock.mockResolvedValueOnce(new Response("{}", { status: 401 }));
    const res = await request(w, API);
    expect(res.status).toBe(401);
    expect(w.store.has("planner-api-build-42")).toBe(false);
    expect(w.store.has("planner-pages-build-42")).toBe(false);
  });

  it("serves a fresh cached API response offline but not one older than 7 days", async () => {
    w.fetchMock.mockResolvedValueOnce(new Response('{"a":1}', { status: 200 }));
    await request(w, API);
    w.fetchMock.mockRejectedValue(new Error("offline"));
    const fresh = await request(w, API);
    expect(fresh.status).toBe(200);

    const old = new Response('{"a":1}', { headers: { "x-sw-cached-at": new Date(Date.now() - 8 * 24 * 3600 * 1000).toISOString() } });
    w.store.get("planner-api-build-42")!.set(new Request(API).url, old);
    const stale = await request(w, API);
    expect(stale.status).toBe(503);
    expect(w.store.get("planner-api-build-42")!.size).toBe(0);
  });
});
