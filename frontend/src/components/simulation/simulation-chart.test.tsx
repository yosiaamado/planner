import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { SaldoTooltip } from "./simulation-chart";

describe("SaldoTooltip", () => {
  it("calls the figure a balance", () => {
    render(<SaldoTooltip bulan="2027-03" saldo={4567739} />);
    expect(screen.getByText("Saldo")).toBeInTheDocument();
    expect(screen.getByText("Rp4.567.739")).toBeInTheDocument();
  });
});
