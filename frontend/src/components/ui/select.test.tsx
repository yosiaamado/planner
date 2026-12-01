import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { describe, expect, it, vi } from "vitest";
import { Field } from "./field";
import { Select } from "./select";

const options = [
  { value: "a", label: "Bulanan" },
  { value: "b", label: "Mingguan", description: "Tiap Senin" },
  { value: "c", label: "Tahunan", disabled: true },
];

function Harness({ onChange = () => {} }: { onChange?: (v: string) => void }) {
  const [v, setV] = useState<string | null>(null);
  return (
    <Field label="Periode">
      {(p) => (
        <Select
          {...p}
          value={v}
          options={options}
          placeholder="Pilih periode"
          onValueChange={(x) => {
            setV(x);
            onChange(x);
          }}
        />
      )}
    </Field>
  );
}

describe("Select", () => {
  it("is labelled by Field, opens with Enter, selects with ArrowDown+Enter and returns focus on Escape", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<Harness onChange={onChange} />);
    const trigger = screen.getByLabelText("Periode");
    expect(trigger).toHaveTextContent("Pilih periode");
    trigger.focus();
    await user.keyboard("{Enter}");
    expect(await screen.findByRole("listbox")).toBeInTheDocument();
    await user.keyboard("{Escape}");
    expect(screen.queryByRole("listbox")).not.toBeInTheDocument();
    expect(trigger).toHaveFocus();

    await user.keyboard("{ArrowDown}");
    expect(await screen.findByRole("listbox")).toBeInTheDocument();
    await user.keyboard("{ArrowDown}{Enter}");
    expect(onChange).toHaveBeenCalledWith("b");
    expect(trigger).toHaveTextContent("Mingguan");
    expect(trigger).not.toHaveTextContent("Tiap Senin");
  });

  it("does not select disabled options", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<Harness onChange={onChange} />);
    await user.click(screen.getByLabelText("Periode"));
    const opt = await screen.findByRole("option", { name: "Tahunan" });
    expect(opt).toHaveAttribute("aria-disabled", "true");
    await user.click(opt);
    expect(onChange).not.toHaveBeenCalled();
  });
});
