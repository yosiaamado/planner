import { describe, expect, it } from "vitest";
import { isActive, MORE_NAV } from "./nav-items";

describe("nav items", () => {
  it("MORE_NAV contains Tabungan /tabungan right after Pinjaman", () => {
    const i = MORE_NAV.findIndex((n) => n.href === "/tabungan");
    expect(i).toBeGreaterThan(0);
    expect(MORE_NAV[i]).toMatchObject({ label: "Tabungan", description: "Setor, tarik, dan saldo tabungan" });
    expect(MORE_NAV[i - 1].href).toBe("/pinjaman");
  });

  it("marks Lainnya active on the Tabungan page", () => {
    expect(isActive("/tabungan", "/lainnya")).toBe(true);
  });
});
