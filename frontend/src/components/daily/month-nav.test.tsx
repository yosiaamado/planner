import { screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { renderWithClient } from "@/test/render";
import { parseBulanParam, useBulanParam } from "./month-nav";

const replace = vi.fn();
let search = "";
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  usePathname: () => "/daily",
  useSearchParams: () => new URLSearchParams(search),
}));

function Probe() {
  const { bulan } = useBulanParam();
  return <p data-testid="bulan">{bulan}</p>;
}

beforeEach(() => {
  resetMockState();
  replace.mockClear();
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-10T05:00:00Z"));
});

describe("useBulanParam", () => {
  it("ignores implausible months before the settings bounds are known", () => {
    expect(parseBulanParam("9999-12", "2026-12")).toBe("2026-12");
    expect(parseBulanParam("2027-03", "2026-12")).toBe("2027-03");
    expect(parseBulanParam("1999-12", "2026-12")).toBe("2026-12");
  });

  it.each([
    ["9999-12", "2046-12"],
    ["2001-01", "2016-12"],
  ])("clamps ?bulan=%s to the planning bounds and rewrites the URL", async (raw, clamped) => {
    search = `bulan=${raw}`;
    renderWithClient(<Probe />);
    await waitFor(() => expect(screen.getByTestId("bulan")).toHaveTextContent(clamped));
    await waitFor(() => expect(replace).toHaveBeenCalledWith(`/daily?bulan=${clamped}`, { scroll: false }));
  });

  it("leaves an in-range month alone", async () => {
    search = "bulan=2027-03";
    renderWithClient(<Probe />);
    await waitFor(() => expect(screen.getByTestId("bulan")).toHaveTextContent("2027-03"));
    await new Promise((r) => setTimeout(r, 50));
    expect(replace).not.toHaveBeenCalled();
  });
});
