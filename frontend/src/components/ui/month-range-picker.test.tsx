import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { addMonths, monthOf, todayJakarta } from "@/lib/month";
import { MonthRangePicker, type MonthRangePreset } from "./month-range-picker";

const value = { from: "2026-01", to: "2026-03" };

async function open(presets?: MonthRangePreset[]) {
  const user = userEvent.setup();
  const onChange = vi.fn();
  render(<MonthRangePicker value={value} onValueChange={onChange} presets={presets} aria-label="Rentang" />);
  await user.click(screen.getByLabelText("Rentang"));
  return { user, onChange };
}

describe("MonthRangePicker", () => {
  it("summarises the range on the trigger", () => {
    render(<MonthRangePicker value={value} onValueChange={() => {}} aria-label="Rentang" />);
    expect(screen.getByLabelText("Rentang")).toHaveTextContent("Jan 2026 – Mar 2026 (3 bulan)");
  });

  it("two clicks commit from/to", async () => {
    const { user, onChange } = await open();
    await user.click(screen.getByRole("button", { name: "Mei 2026" }));
    expect(onChange).not.toHaveBeenCalled();
    await user.click(screen.getByRole("button", { name: "Agustus 2026" }));
    expect(onChange).toHaveBeenCalledWith({ from: "2026-05", to: "2026-08" });
  });

  it("swaps a reversed pair", async () => {
    const { user, onChange } = await open();
    await user.click(screen.getByRole("button", { name: "Agustus 2026" }));
    await user.click(screen.getByRole("button", { name: "Mei 2026" }));
    expect(onChange).toHaveBeenCalledWith({ from: "2026-05", to: "2026-08" });
  });

  it("rejects a span over maxSpan with a message and does not commit", async () => {
    const { user, onChange } = await open();
    await user.click(screen.getByRole("button", { name: "Januari 2026" }));
    for (let i = 0; i < 3; i++) await user.click(screen.getByRole("button", { name: "Tahun berikutnya" }));
    await user.click(screen.getByRole("button", { name: "Januari 2029" }));
    expect(screen.getByText("Maksimal 36 bulan.")).toBeInTheDocument();
    expect(onChange).not.toHaveBeenCalled();
    await user.click(screen.getByRole("button", { name: "Tahun sebelumnya" }));
    await user.click(screen.getByRole("button", { name: "Desember 2028" }));
    expect(onChange).toHaveBeenCalledWith({ from: "2026-01", to: "2028-12" });
  });

  it("preset spans from the current month", async () => {
    const { user, onChange } = await open([{ label: "12 bulan", months: 12 }]);
    await user.click(screen.getByRole("button", { name: "12 bulan" }));
    const cur = monthOf(todayJakarta());
    expect(onChange).toHaveBeenCalledWith({ from: cur, to: addMonths(cur, 11) });
  });
});
