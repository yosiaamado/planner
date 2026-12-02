import { screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { renderWithClient } from "@/test/render";
import { RencanaView } from "./rencana-view";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useSearchParams: () => new URLSearchParams("from=2026-12&to=2027-03"),
}));

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-10T05:00:00Z"));
  resetMockState();
});
afterEach(() => vi.useRealTimers());

describe("Rencana living-cost warning", () => {
  it("marks only the month in peringatan", async () => {
    renderWithClient(<RencanaView />);
    const warn = await screen.findByRole("button", { name: /kurang Rp366\.667/ });
    expect(warn).toHaveAccessibleName(/Sisa untuk hidup Januari 2027 Rp2\.500\.000/);
    const header = warn.closest("th") as HTMLElement;
    expect(header).toHaveTextContent("Jan");
    expect(within(screen.getAllByRole("row")[0]).getAllByRole("button", { name: /estimasi biaya hidup/ })).toHaveLength(1);
  });
});
