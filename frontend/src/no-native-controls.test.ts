import { readdirSync, readFileSync } from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";

function tsxFiles(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((e) => {
    const full = path.join(dir, e.name);
    return e.isDirectory() ? tsxFiles(full) : e.name.endsWith(".tsx") ? [full] : [];
  });
}

describe("design-system pickers", () => {
  it("no tsx file uses a native select, month or date input", () => {
    const offenders = tsxFiles(__dirname).filter((f) => /<select\b|type=\{?["'](month|date|datetime-local)["']/.test(readFileSync(f, "utf8")));
    expect(offenders.map((f) => path.relative(__dirname, f))).toEqual([]);
  });

  it("no tsx file uses a native checkbox (use RoundCheck)", () => {
    const offenders = tsxFiles(__dirname).filter((f) => /type=\{?["']checkbox["']/.test(readFileSync(f, "utf8")));
    expect(offenders.map((f) => path.relative(__dirname, f))).toEqual([]);
  });
});
