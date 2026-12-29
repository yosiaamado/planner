import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { SaldoTooltip } from "./simulation-chart";

const spay = { index: 0, name: "SpayLater", saldo: 4567739 };

describe("SaldoTooltip", () => {
  it("labels the figure as saldo when there is one scenario", () => {
    render(<SaldoTooltip bulan="2027-03" rows={[spay]} compare={false} />);
    expect(screen.getByText("Saldo")).toBeInTheDocument();
    expect(screen.queryByText("SpayLater")).not.toBeInTheDocument();
  });

  it("names each scenario under a saldo heading when comparing", () => {
    render(<SaldoTooltip bulan="2027-03" rows={[spay, { index: 1, name: "Kredivo", saldo: 1000000 }]} compare />);
    expect(screen.getByText("Saldo Maret 2027")).toBeInTheDocument();
    expect(screen.getByText("SpayLater")).toBeInTheDocument();
    expect(screen.getByText("Kredivo")).toBeInTheDocument();
  });
});
