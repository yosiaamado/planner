import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { Combobox } from "./combobox";
import { Field } from "./field";

const options = [
  { value: "1", label: "Paylater A" },
  { value: "2", label: "Paylater D" },
  { value: "3", label: "Kartu Kredit Mandiri", keywords: ["cc", "visa"] },
  { value: "4", label: "Dompet Digital" },
];

function Harness({ onChange = () => {} }: { onChange?: (v: string) => void }) {
  const [v, setV] = useState<string | null>(null);
  return (
    <Field label="Platform">
      {(p) => (
        <Combobox
          {...p}
          value={v}
          options={options}
          placeholder="Pilih platform"
          onValueChange={(x) => {
            setV(x);
            onChange(x);
          }}
        />
      )}
    </Field>
  );
}

function stubWidth(wide: boolean) {
  const real = window.matchMedia;
  window.matchMedia = ((q: string) => ({
    matches: q.includes("min-width") ? wide : q.includes("prefers-reduced-motion"),
    media: q, onchange: null, addEventListener() {}, removeEventListener() {}, addListener() {}, removeListener() {}, dispatchEvent: () => false,
  })) as unknown as typeof window.matchMedia;
  return () => {
    window.matchMedia = real;
  };
}

let restore: (() => void) | undefined;
afterEach(() => restore?.());

describe("Combobox", () => {
  it("does not focus the search input in the mobile sheet, so the keyboard stays closed", async () => {
    restore = stubWidth(false);
    const user = userEvent.setup();
    render(<Harness />);
    await user.click(screen.getByLabelText("Platform"));
    expect(screen.getByRole("combobox")).not.toHaveFocus();
    expect(screen.getByRole("listbox")).toHaveFocus();
  });

  it("filters by typed text", async () => {
    restore = stubWidth(true);
    const user = userEvent.setup();
    render(<Harness />);
    await user.click(screen.getByLabelText("Platform"));
    await user.keyboard("paylater");
    expect(screen.getAllByRole("option").map((o) => o.textContent)).toEqual(["Paylater A", "Paylater D"]);
  });

  it("matches keyword aliases case-insensitively, picks with Enter and returns focus to the trigger", async () => {
    restore = stubWidth(true);
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<Harness onChange={onChange} />);
    const trigger = screen.getByLabelText("Platform");
    await user.click(trigger);
    await user.keyboard("VISA");
    expect(screen.getAllByRole("option")).toHaveLength(1);
    await user.keyboard("{Enter}");
    expect(onChange).toHaveBeenCalledWith("3");
    expect(trigger).toHaveTextContent("Kartu Kredit Mandiri");
    expect(trigger).toHaveFocus();
  });

  it("shows the empty text when nothing matches", async () => {
    restore = stubWidth(true);
    const user = userEvent.setup();
    render(<Harness />);
    await user.click(screen.getByLabelText("Platform"));
    await user.keyboard("zzz");
    expect(screen.queryAllByRole("option")).toHaveLength(0);
    expect(screen.getByText("Tidak ditemukan")).toBeInTheDocument();
  });

  it("moves the active option with ArrowDown", async () => {
    restore = stubWidth(true);
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<Harness onChange={onChange} />);
    await user.click(screen.getByLabelText("Platform"));
    await user.keyboard("{ArrowDown}{Enter}");
    expect(onChange).toHaveBeenCalledWith("2");
  });
});
