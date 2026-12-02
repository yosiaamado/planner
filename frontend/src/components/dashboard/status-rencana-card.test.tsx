import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { makeDashboard } from "@/mocks/fixtures";
import { StatusRencanaCard } from "./status-rencana-card";

const base = makeDashboard();
const status = {
  level: "waspada" as const,
  levelDasar: "on_track" as const,
  persen: -2.5,
  selisih: -250000,
  asetProyeksi: 9750000,
  asetRencana: 10000000,
  saldoProyeksi: 7250000,
  keluarRencana: 10000000,
  terlambat: [{ platformId: "p1", name: "Kredivo", jenis: "cicilan_utang" as const, jatuhTempo: "2026-12-05", rencana: 1200000, realisasi: 0, sisa: 1200000, status: "belum" as const }],
  totalTerlambat: 1200000,
};

describe("StatusRencanaCard", () => {
  it("renders the level label and highlights only the active segment", () => {
    render(<StatusRencanaCard d={{ ...base, statusRencana: status }} index={0} />);
    expect(screen.getByText("Status rencana")).toBeInTheDocument();
    expect(screen.getByText("Waspada", { selector: "p" })).toBeInTheDocument();
    expect(screen.getByText("-2,5% dari rencana keluar bulan ini")).toBeInTheDocument();
    const segments = within(screen.getByRole("list", { name: "Tingkat status rencana" })).getAllByRole("listitem");
    expect(segments).toHaveLength(5);
    expect(segments.map((s) => s.getAttribute("aria-current"))).toEqual([null, null, "true", null, null]);
  });

  it("lists overdue platforms", () => {
    render(<StatusRencanaCard d={{ ...base, statusRencana: status }} index={0} />);
    expect(screen.getByText("Lewat jatuh tempo")).toBeInTheDocument();
    expect(screen.getByText("Kredivo · sisa Rp1.200.000")).toBeInTheDocument();
  });

  it("omits the overdue heading when nothing is late", () => {
    render(<StatusRencanaCard d={{ ...base, statusRencana: { ...status, terlambat: [], totalTerlambat: 0 } }} index={0} />);
    expect(screen.queryByText("Lewat jatuh tempo")).not.toBeInTheDocument();
  });

  it("shows a hint when statusRencana is null", () => {
    render(<StatusRencanaCard d={{ ...base, statusRencana: null }} index={0} />);
    expect(screen.getByText("Rencana belum dimulai")).toBeInTheDocument();
  });
});
