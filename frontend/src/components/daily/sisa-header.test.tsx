import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { DailyOverview } from "@/lib/api/daily";
import { dailyLinks } from "@/mocks/fixtures-daily";
import { SisaHeader } from "./sisa-header";

const base: DailyOverview = {
  bulan: "2026-12", today: "2026-12-10", daysInMonth: 31, remainingDays: 22, links: dailyLinks,
  budget: 2400000, spent: 945000, spentToday: 45000, sisaBulanIni: 1455000, sisaPerHari: 66136, jatahHariIni: 68181, sisaHariIni: 23181,
  overBudget: false, income: { rencana: 0, realisasi: 150000 }, perDay: [], perCategory: [], categoryBudgetTotal: 0,
};

describe("SisaHeader", () => {
  it("shows what is left today and per day", () => {
    render(<SisaHeader overview={base} />);
    expect(screen.getByText("Sisa hari ini")).toBeInTheDocument();
    expect(screen.getByText("Rp23.181")).toBeInTheDocument();
    expect(screen.getByText("Rp66.136/hari")).toBeInTheDocument();
    expect(screen.getByText("Rp1.455.000")).toBeInTheDocument();
    expect(screen.queryByText(/Melebihi/)).not.toBeInTheDocument();
  });

  it("states the overspend in words, not only by colour", () => {
    render(<SisaHeader overview={{ ...base, spent: 2500000, sisaBulanIni: -100000, sisaPerHari: 0, sisaHariIni: -45000, overBudget: true }} />);
    expect(screen.getByText("Melebihi budget Rp100.000")).toBeInTheDocument();
    expect(screen.getByText("-Rp45.000")).toBeInTheDocument();
  });

  it("falls back to the month figure for a past month", () => {
    render(<SisaHeader overview={{ ...base, bulan: "2026-11", remainingDays: 0, sisaPerHari: null, jatahHariIni: null, sisaHariIni: null }} />);
    expect(screen.getByText("Sisa November 2026")).toBeInTheDocument();
    expect(screen.getByText("Bulan selesai")).toBeInTheDocument();
    expect(screen.queryByText(/\/hari/)).not.toBeInTheDocument();
  });

  it("points to Pengaturan when no expense platform is linked", () => {
    render(<SisaHeader overview={{ ...base, links: { expense: null, income: null }, budget: 0, spent: 0, sisaBulanIni: 0 }} />);
    expect(screen.getByRole("link", { name: "Atur di Pengaturan" })).toHaveAttribute("href", "/pengaturan");
  });
});
