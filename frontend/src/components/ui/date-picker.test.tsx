import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { addDays, todayJakarta } from "@/lib/month";
import { DatePicker } from "./date-picker";

describe("DatePicker", () => {
  it("starts the week on Monday and clicking a day commits the ISO date", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<DatePicker value="2026-12-03" onValueChange={onChange} aria-label="Tanggal" />);
    const trigger = screen.getByLabelText("Tanggal");
    expect(trigger).toHaveTextContent("3 Des 2026");
    await user.click(trigger);
    expect(screen.getAllByRole("columnheader").map((h) => h.textContent)).toEqual(["Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min"]);
    await user.click(screen.getByRole("button", { name: "10 Desember 2026" }));
    expect(onChange).toHaveBeenCalledWith("2026-12-10");
  });

  it("places 1 Desember 2026 (a Tuesday) in the second column", async () => {
    const user = userEvent.setup();
    render(<DatePicker value="2026-12-03" onValueChange={() => {}} aria-label="Tanggal" />);
    await user.click(screen.getByLabelText("Tanggal"));
    const cells = within(screen.getAllByRole("row")[1]).getAllByRole("gridcell", { hidden: true });
    expect(within(cells[0]).queryByRole("button")).toBeNull();
    expect(within(cells[1]).getByRole("button", { name: "1 Desember 2026" })).toBeInTheDocument();
  });

  it("Hari ini selects today in Asia/Jakarta", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<DatePicker value={null} onValueChange={onChange} aria-label="Tanggal" />);
    await user.click(screen.getByLabelText("Tanggal"));
    await user.click(screen.getByRole("button", { name: "Hari ini" }));
    expect(onChange).toHaveBeenCalledWith(todayJakarta());
  });

  it("arrow keys cross month boundaries and stop at max", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<DatePicker value="2026-12-31" min="2026-12-01" max="2027-01-02" onValueChange={onChange} aria-label="Tanggal" />);
    await user.click(screen.getByLabelText("Tanggal"));
    expect(screen.getByRole("button", { name: "31 Desember 2026" })).toHaveFocus();
    await user.keyboard("{ArrowRight}");
    expect(screen.getByRole("button", { name: "1 Januari 2027" })).toHaveFocus();
    await user.keyboard("{ArrowDown}");
    expect(screen.getByRole("button", { name: "2 Januari 2027" })).toHaveFocus();
    await user.keyboard("{Enter}");
    expect(onChange).toHaveBeenCalledWith("2027-01-02");
  });

  it("ignores clicks on days outside min", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<DatePicker value="2026-12-15" min="2026-12-10" onValueChange={onChange} aria-label="Tanggal" />);
    await user.click(screen.getByLabelText("Tanggal"));
    const early = screen.getByRole("button", { name: "9 Desember 2026" });
    expect(early).toHaveAttribute("aria-disabled", "true");
    await user.click(early);
    expect(onChange).not.toHaveBeenCalled();
  });

  it("header opens year grid, then month grid, then the day grid for the picked month", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<DatePicker value="2026-12-03" onValueChange={onChange} aria-label="Tanggal" />);
    await user.click(screen.getByLabelText("Tanggal"));
    await user.click(screen.getByRole("button", { name: "Desember 2026" }));
    const years = screen.getByRole("group", { name: "Pilih tahun" });
    expect(within(years).getByRole("button", { name: "2026" })).toHaveAttribute("aria-pressed", "true");
    await user.click(screen.getByRole("button", { name: "Tahun berikutnya" }));
    expect(within(years).getByRole("button", { name: "2033" })).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Tahun sebelumnya" }));
    await user.click(within(years).getByRole("button", { name: "2028" }));
    const months = screen.getByRole("group", { name: "Pilih bulan" });
    expect(within(months).getByRole("button", { name: "Desember" })).toHaveAttribute("aria-pressed", "true");
    await user.click(within(months).getByRole("button", { name: "Maret" }));
    expect(screen.getByRole("button", { name: "Maret 2028" })).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "15 Maret 2028" }));
    expect(onChange).toHaveBeenCalledWith("2028-03-15");
  });

  it("disables years and months entirely before min", async () => {
    const user = userEvent.setup();
    render(<DatePicker value="2026-12-15" min="2026-12-10" onValueChange={() => {}} aria-label="Tanggal" />);
    await user.click(screen.getByLabelText("Tanggal"));
    await user.click(screen.getByRole("button", { name: "Desember 2026" }));
    expect(screen.getByRole("button", { name: "2025" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "2026" })).toBeEnabled();
    await user.click(screen.getByRole("button", { name: "2026" }));
    expect(screen.getByRole("button", { name: "November" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Desember" })).toBeEnabled();
  });

  it("paging years in the month view clamps to min (no fully disabled day grid)", async () => {
    const user = userEvent.setup();
    render(<DatePicker value="2027-03-10" min="2026-06-15" onValueChange={() => {}} aria-label="Tanggal" />);
    await user.click(screen.getByLabelText("Tanggal"));
    await user.click(screen.getByRole("button", { name: "Maret 2027" }));
    await user.click(screen.getByRole("button", { name: "2027" }));
    await user.click(screen.getByRole("button", { name: "Tahun sebelumnya" }));
    await user.keyboard("{Escape}");
    // Cursor was 2026-03-10 (< min); clamped to June 2026 instead.
    expect(screen.getByRole("button", { name: "Juni 2026" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "15 Juni 2026" })).toBeEnabled();
  });

  it("Escape in year/month view returns to the day view without closing", async () => {
    const user = userEvent.setup();
    render(<DatePicker value="2026-12-03" onValueChange={() => {}} aria-label="Tanggal" />);
    await user.click(screen.getByLabelText("Tanggal"));
    await user.click(screen.getByRole("button", { name: "Desember 2026" }));
    await user.keyboard("{Escape}");
    expect(screen.getByRole("grid")).toBeInTheDocument();
    await user.keyboard("{Escape}");
    expect(screen.queryByRole("grid")).not.toBeInTheDocument();
  });

  it("addDays rolls over month and year", () => {
    expect(addDays("2026-12-31", 1)).toBe("2027-01-01");
    expect(addDays("2026-03-01", -1)).toBe("2026-02-28");
  });
});
