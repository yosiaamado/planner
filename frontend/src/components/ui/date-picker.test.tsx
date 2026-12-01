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

  it("addDays rolls over month and year", () => {
    expect(addDays("2026-12-31", 1)).toBe("2027-01-01");
    expect(addDays("2026-03-01", -1)).toBe("2026-02-28");
  });
});
