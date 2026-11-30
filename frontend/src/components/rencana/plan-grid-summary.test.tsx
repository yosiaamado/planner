import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { PlanGrid } from "./plan-grid";

// Real API clamps summary to bulanMulaiRencana, so summary can start later than months[0].
describe("PlanGrid summary alignment", () => {
  it("puts footer totals under their own month when summary omits the first grid month", () => {
    const row = { bulan: "2026-12", masuk: 100, keluar: 40, sisa: 60, saldo: 777, status: "aman" };
    const data = { months: ["2026-11", "2026-12"], groups: [], summary: [row] } as never;
    render(<PlanGrid data={data} onEdit={() => {}} />);
    const saldoRow = screen.getByRole("row", { name: /saldo/i });
    const cells = within(saldoRow).getAllByRole("cell");
    expect(cells[0]).not.toHaveTextContent("777");
    expect(cells[1]).toHaveTextContent("777");
  });
});
