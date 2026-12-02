import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { makeLivingCost, makeLivingCostUnset } from "@/mocks/fixtures-living-cost";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { DashboardView } from "./dashboard-view";

vi.mock("recharts", () => import("@/test/recharts-stub"));

beforeEach(() => resetMockState());

const useLiving = (body: unknown) => server.use(http.get("*/api/living-cost", () => HttpResponse.json(body as object)));

describe("living cost cards", () => {
  it("renders pacing numbers, the saldo-limited note and the estimasi average", async () => {
    renderWithClient(<DashboardView />);
    const pacing = await screen.findByRole("region", { name: "Biaya hidup" }, { timeout: 3000 });
    expect(within(pacing).getByText("Rp100.000")).toBeInTheDocument();
    expect(within(pacing).getByText("Rp700.000")).toBeInTheDocument();
    expect(within(pacing).getByText("Dibatasi saldo tersedia setelah tagihan")).toBeInTheDocument();
    expect(within(pacing).getByText("Sisa jatah per hari (22 hari lagi)")).toBeInTheDocument();
    expect(within(pacing).getByText("Periode 25 Nov – 24 Des")).toBeInTheDocument();
    expect(within(pacing).getByRole("progressbar", { name: "Terpakai dibanding rencana" })).toHaveAttribute("aria-valuetext", "Terpakai Rp1.200.000 dari rencana Rp3.000.000");
    expect(within(pacing).getByText("-Rp800.000")).toBeInTheDocument();
    const est = await screen.findByRole("region", { name: "Estimasi biaya hidup" }, { timeout: 3000 });
    expect(within(est).getByText("Rp2.866.667")).toBeInTheDocument();
    expect(within(est).getByText("Naik")).toBeInTheDocument();
    expect(est.querySelectorAll("ul > :not(li)")).toHaveLength(0);
    expect(within(est).getByText(/Rp133\.333 di bawah/)).toBeInTheDocument();
  });

  it("points to Pengaturan when no Daily Budget platform is set", async () => {
    useLiving(makeLivingCostUnset());
    renderWithClient(<DashboardView />);
    expect(await screen.findByText(/Atur platform Daily Budget di/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Pengaturan" })).toHaveAttribute("href", "/pengaturan");
    expect(screen.getByText("Belum cukup data biaya hidup.")).toBeInTheDocument();
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
  });

  it("says so when there is no living-cost plan, and when history is under 3 periods", async () => {
    const b = makeLivingCost();
    b.pacing = { ...b.pacing!, rencana: 0 };
    b.estimasi = { ...b.estimasi!, jumlahBulan: 1, tren: "stabil", bulan: b.estimasi!.bulan.slice(2) };
    useLiving(b);
    renderWithClient(<DashboardView />);
    expect(await screen.findByText("Belum ada rencana biaya hidup bulan ini.")).toBeInTheDocument();
    expect(screen.getByText("Rata-rata 1 bulan terakhir")).toBeInTheDocument();
    expect(screen.getByText("Baru 1 periode yang punya data.")).toBeInTheDocument();
  });

  it("shows hemat instead of boros when spending is under the pace", async () => {
    const b = makeLivingCost();
    b.pacing = { ...b.pacing!, terpakai: 600000, selisih: 300000, dibatasiSaldo: false };
    useLiving(b);
    renderWithClient(<DashboardView />);
    expect(await screen.findByText("Hemat Rp300.000 dari jatah")).toBeInTheDocument();
    expect(screen.queryByText(/Dibatasi saldo/)).not.toBeInTheDocument();
  });

  it("shows the dashboard warning for the first short month and recovers from an error via retry", async () => {
    const user = userEvent.setup();
    let fail = true;
    server.use(http.get("*/api/living-cost", () => (fail ? new HttpResponse(null, { status: 500 }) : HttpResponse.json(makeLivingCost()))));
    renderWithClient(<DashboardView />);
    expect(await screen.findByText("Biaya hidup belum bisa dimuat")).toBeInTheDocument();
    expect(screen.queryByRole("status")).not.toBeInTheDocument();
    fail = false;
    await user.click(screen.getByRole("button", { name: "Coba lagi" }));
    expect(await screen.findByRole("status")).toHaveTextContent("Sisa untuk hidup Januari 2027 Rp2.500.000, kurang Rp366.667 dari estimasi biaya hidup.");
    expect(await screen.findByRole("region", { name: "Biaya hidup" }, { timeout: 3000 })).toBeInTheDocument();
  });
});
