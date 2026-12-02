import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { renderWithClient } from "@/test/render";
import { PlanGrid } from "./plan-grid";

const extra = { selisihRealisasiRencana: { masuk: 0, keluar: 0, sisa: 50 }, realisasiSisa: 55, mutasiTabungan: 10, tabungan: 30, totalAset: 807 };
const empty = { masuk: null, keluar: null, sisa: null, saldo: null, status: null, realisasiSisa: null, mutasiTabungan: null, tabungan: null, totalAset: null };

// Real API clamps summary to bulanMulaiRencana, so summary can start later than months[0].
describe("PlanGrid summary alignment", () => {
  it("puts footer totals under their own month when summary omits the first grid month", () => {
    const row = { bulan: "2026-12", masuk: 100, keluar: 40, sisa: 60, saldo: 777, status: "aman", ...extra };
    const data = { months: ["2026-11", "2026-12"], groups: [], summary: [row] } as never;
    renderWithClient(<PlanGrid data={data} onEdit={() => {}} />);
    const saldoRow = screen.getByRole("row", { name: /saldo/i });
    const cells = within(saldoRow).getAllByRole("cell");
    expect(cells[0]).not.toHaveTextContent("777");
    expect(cells[1]).toHaveTextContent("777");
  });

  it("footer shows Realisasi, Selisih, Saldo utama, Tabungan, Total aset; future months show a dash", () => {
    const rows = [
      { bulan: "2026-12", masuk: 100, keluar: 40, sisa: 60, saldo: 777, status: "aman", ...extra },
      { bulan: "2027-01", masuk: 100, keluar: 40, sisa: 60, saldo: 800, status: "aman", ...extra, realisasiSisa: null },
      { bulan: "2026-11", ...empty },
    ];
    const data = { months: ["2026-12", "2027-01"], groups: [], summary: rows } as never;
    renderWithClient(<PlanGrid data={data} onEdit={() => {}} />);
    const cellsOf = (name: RegExp) => within(screen.getByRole("row", { name })).getAllByRole("cell");
    expect(cellsOf(/^Realisasi/)[0]).toHaveTextContent("Rp55");
    expect(within(cellsOf(/^Realisasi/)[1]).getByLabelText("Tidak ada data")).toBeInTheDocument();
    expect(cellsOf(/^Selisih/)[0]).toHaveTextContent("+Rp50");
    expect(within(cellsOf(/^Selisih/)[1]).getByLabelText("Tidak ada data")).toBeInTheDocument();
    expect(cellsOf(/^Saldo utama/)[0]).toHaveTextContent("Rp777");
    expect(cellsOf(/^Tabungan/)[0]).toHaveTextContent("Rp30");
    expect(cellsOf(/^Total aset/)[1]).toHaveTextContent("Rp807");
    expect(screen.getByRole("row", { name: /^Ke tabungan/ })).toBeInTheDocument();
  });

  it("footer shows a Join Plan row before Total aset only when some month has a balance", () => {
    const base = { bulan: "2026-12", masuk: 100, keluar: 40, sisa: 60, saldo: 777, status: "aman", ...extra, mutasiJoinPlan: 0 };
    const render = (joinPlan: number) => {
      const data = { months: ["2026-12"], groups: [], summary: [{ ...base, joinPlan }] } as never;
      return renderWithClient(<PlanGrid data={data} onEdit={() => {}} />);
    };
    const first = render(1_500_000);
    const labels = screen.getAllByRole("rowheader").map((h) => h.textContent);
    expect(labels.indexOf("Join Plan")).toBeGreaterThan(-1);
    expect(labels.indexOf("Join Plan")).toBe(labels.indexOf("Total aset") - 1);
    expect(within(screen.getByRole("row", { name: /^Join Plan/ })).getAllByRole("cell")[0]).toHaveTextContent("Rp1.500.000");
    first.unmount();

    render(0);
    expect(screen.queryByRole("row", { name: /^Join Plan/ })).not.toBeInTheDocument();
  });
});
