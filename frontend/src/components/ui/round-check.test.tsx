import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { RoundCheck } from "./round-check";

describe("RoundCheck", () => {
  it("toggles with Space and Enter and reports the next value", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<RoundCheck label="Timpa" checked={false} onCheckedChange={onChange} />);
    await user.tab();
    await user.keyboard(" ");
    expect(onChange).toHaveBeenLastCalledWith(true);
    await user.keyboard("{Enter}");
    expect(onChange).toHaveBeenCalledTimes(2);
  });

  it("reflects checked in aria-checked and reports false when unchecking", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    const { rerender } = render(<RoundCheck label="Timpa" checked={false} onCheckedChange={onChange} />);
    expect(screen.getByRole("checkbox", { name: "Timpa" })).toHaveAttribute("aria-checked", "false");
    rerender(<RoundCheck label="Timpa" checked onCheckedChange={onChange} />);
    expect(screen.getByRole("checkbox", { name: "Timpa" })).toHaveAttribute("aria-checked", "true");
    await user.click(screen.getByRole("checkbox", { name: "Timpa" }));
    expect(onChange).toHaveBeenCalledWith(false);
  });

  it("an unchecked sebagian circle is announced as mixed", () => {
    render(<RoundCheck label="Centang Kos" checked={false} tone="sebagian" onCheckedChange={() => {}} />);
    expect(screen.getByRole("checkbox", { name: "Centang Kos" })).toHaveAttribute("aria-checked", "mixed");
  });

  it("does not toggle while disabled", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(<RoundCheck label="Timpa" checked={false} disabled onCheckedChange={onChange} />);
    await user.click(screen.getByRole("checkbox", { name: "Timpa" }));
    expect(onChange).not.toHaveBeenCalled();
  });

  it("is a read-only image without a button role when there is no handler", () => {
    render(<RoundCheck label="Status Kos: Lunas" checked tone="penuh" />);
    expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Status Kos: Lunas" })).toBeInTheDocument();
  });

  it("is toggled by clicking the text of a wrapping label", async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    render(
      <label>
        <RoundCheck label="Timpa" checked={false} onCheckedChange={onChange} />
        Timpa nilai
      </label>,
    );
    await user.click(screen.getByText("Timpa nilai"));
    expect(onChange).toHaveBeenCalledWith(true);
  });
});
