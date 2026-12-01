import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { server } from "@/mocks/server";
import { resetMockState } from "@/mocks/handlers/state";
import { renderWithClient } from "@/test/render";
import { RencanaView } from "./rencana-view";

const replace = vi.fn();
let search = "";
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  useSearchParams: () => new URLSearchParams(search),
}));

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-10T05:00:00Z"));
  resetMockState();
  replace.mockClear();
});
afterEach(() => vi.useRealTimers());

const trigger = () => screen.findByRole("button", { name: "Pilih rentang bulan" });

describe("Rencana month range", () => {
  it("renders one column per month of ?from&to", async () => {
    search = "from=2026-12&to=2027-05";
    renderWithClient(<RencanaView />);
    await screen.findByRole("img", { name: /Pinjaman 15 jt, Januari 2027/ });
    expect(within(screen.getAllByRole("row")[0]).getAllByRole("columnheader")).toHaveLength(8);
    expect(await trigger()).toHaveTextContent("Des 2026 – Mei 2027 (6 bulan)");
  });

  it("keeps a legacy ?from link working as 12 months", async () => {
    search = "from=2027-02";
    renderWithClient(<RencanaView />);
    expect(await trigger()).toHaveTextContent("Feb 2027 – Jan 2028 (12 bulan)");
  });

  it.each([
    ["to before from", "from=2027-05&to=2027-01"],
    ["span over 36", "from=2026-01&to=2030-01"],
    ["garbage", "from=abc&to=xyz"],
    ["to without from", "to=2027-01"],
  ])("falls back to the next 12 months for %s", async (_name, qs) => {
    search = qs;
    renderWithClient(<RencanaView />);
    expect(await trigger()).toHaveTextContent("Des 2026 – Nov 2027 (12 bulan)");
  });

  it("writes a custom range to the URL", async () => {
    search = "from=2026-12&to=2027-11";
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await trigger());
    await user.click(await screen.findByRole("button", { name: "Oktober 2026" }));
    await user.click(screen.getByRole("button", { name: "Desember 2026" }));
    expect(replace).toHaveBeenCalledWith("/rencana?from=2026-10&to=2026-12", { scroll: false });
  });

  it("writes a preset (from the current month) to the URL", async () => {
    search = "from=2027-03&to=2027-05";
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await trigger());
    await user.click(await screen.findByRole("button", { name: "24 bulan" }));
    expect(replace).toHaveBeenCalledWith("/rencana?from=2026-12&to=2028-11", { scroll: false });
  });

  it("shifts a short range by half its span, keeping its length", async () => {
    search = "from=2027-03&to=2027-05";
    const user = userEvent.setup();
    renderWithClient(<RencanaView />);
    await user.click(await screen.findByRole("button", { name: "Geser ke bulan berikutnya" }));
    expect(replace).toHaveBeenCalledWith("/rencana?from=2027-05&to=2027-07", { scroll: false });
  });

  it("never requests a range outside the settings bounds and rewrites the URL to the default", async () => {
    search = "from=1990-01&to=1990-12";
    const urls: string[] = [];
    const log = ({ request }: { request: Request }) => void urls.push(request.url);
    server.events.on("request:start", log);
    renderWithClient(<RencanaView />);
    await waitFor(async () => expect(await trigger()).toHaveTextContent("Des 2026 – Nov 2027 (12 bulan)"));
    await screen.findByRole("table");
    server.events.removeListener("request:start", log);
    expect(urls.filter((u) => u.includes("/api/plans/grid")).every((u) => u.includes("from=2026-12&to=2027-11"))).toBe(true);
    expect(replace).toHaveBeenCalledWith("/rencana?from=2026-12&to=2027-11", { scroll: false });
  });

  it("rewrites an over-long (37 month) URL to the default range", async () => {
    search = "from=2026-12&to=2029-12";
    renderWithClient(<RencanaView />);
    await vi.waitFor(() => expect(replace).toHaveBeenCalledWith("/rencana?from=2026-12&to=2027-11", { scroll: false }));
  });
});
