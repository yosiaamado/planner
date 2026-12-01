import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { Field } from "./field";
import { MonthPicker } from "./month-picker";

function Harness({ initial = "2026-12", onChange = () => {} }: { initial?: string | null; onChange?: (m: string) => void }) {
  const [v, setV] = useState<string | null>(initial);
  return (
    <Field label="Bulan">
      {(p) => (
        <MonthPicker
          {...p}
          value={v}
          min="2026-03"
          max="2027-06"
          onValueChange={(m) => {
            setV(m);
            onChange(m);
          }}
        />
      )}
    </Field>
  );
}

const realMatchMedia = window.matchMedia;
afterEach(() => {
  window.matchMedia = realMatchMedia;
});

describe("MonthPicker", () => {
  it("shows the Indonesian month name on the trigger and disables months outside min/max", async () => {
    const user = userEvent.setup();
    render(<Harness />);
    const trigger = screen.getByLabelText("Bulan");
    expect(trigger).toHaveTextContent("Desember 2026");
    await user.click(trigger);
    await user.click(screen.getByRole("button", { name: "Tahun sebelumnya" }));
    expect(screen.getByRole("button", { name: "Februari 2026" })).toHaveAttribute("aria-disabled", "true");
    expect(screen.getByRole("button", { name: "Maret 2026" })).not.toHaveAttribute("aria-disabled");
  });

  it("does not commit a disabled month", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<Harness onChange={onChange} />);
    await user.click(screen.getByLabelText("Bulan"));
    await user.click(screen.getByRole("button", { name: "Tahun sebelumnya" }));
    await user.click(screen.getByRole("button", { name: "Januari 2026" }));
    expect(onChange).not.toHaveBeenCalled();
  });

  it("PageDown moves a year, arrows move focus, Enter selects, Escape returns focus", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<Harness initial="2026-05" onChange={onChange} />);
    const trigger = screen.getByLabelText("Bulan");
    await user.click(trigger);
    expect(screen.getByRole("button", { name: "Mei 2026" })).toHaveFocus();
    await user.keyboard("{PageDown}");
    expect(screen.getByRole("button", { name: "Mei 2027" })).toHaveFocus();
    await user.keyboard("{ArrowRight}{Enter}");
    expect(onChange).toHaveBeenCalledWith("2027-06");
    await user.click(trigger);
    await user.keyboard("{Escape}");
    expect(trigger).toHaveFocus();
  });

  it("clears when clearable", async () => {
    const user = userEvent.setup();
    const onClear = vi.fn();
    render(<MonthPicker value="2026-12" onValueChange={() => {}} clearable onClear={onClear} aria-label="Bulan" />);
    await user.click(screen.getByLabelText("Bulan"));
    await user.click(screen.getByRole("button", { name: "Hapus pilihan" }));
    expect(onClear).toHaveBeenCalledTimes(1);
  });

  it("works as a popover on wide screens, with aria-expanded/controls on the trigger", async () => {
    window.matchMedia = ((q: string) => ({ matches: q.includes("min-width"), media: q, addEventListener() {}, removeEventListener() {} })) as unknown as typeof window.matchMedia;
    const user = userEvent.setup();
    render(<Harness />);
    const trigger = screen.getByLabelText("Bulan");
    expect(trigger).toHaveAttribute("aria-expanded", "false");
    await user.click(trigger);
    expect(trigger).toHaveAttribute("aria-expanded", "true");
    const panel = screen.getByRole("dialog", { name: "Pilih bulan" });
    expect(trigger.getAttribute("aria-controls")).toBe(panel.id);
    await user.keyboard("{Escape}");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(trigger).toHaveFocus();
  });
});
