import { afterEach, describe, expect, it } from "vitest";
import { redirectToLogin } from "./client";

const original = window.location;
afterEach(() => Object.defineProperty(window, "location", { configurable: true, value: original }));

describe("redirectToLogin", () => {
  it("navigates to /login with the encoded current path as next", () => {
    const loc = { pathname: "/catat", search: "?bulan=2026-12&q=a b", origin: "http://localhost:3000", href: "" };
    Object.defineProperty(window, "location", { configurable: true, value: loc });
    redirectToLogin();
    expect(loc.href).toBe("http://localhost:3000/login?next=%2Fcatat%3Fbulan%3D2026-12%26q%3Da%20b");
  });
});
