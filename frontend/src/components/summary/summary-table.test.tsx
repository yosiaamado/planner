import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { describe, expect, it, vi } from "vitest";
import { server } from "@/mocks/server";
import { chooseMonth } from "@/test/pickers";
import { renderWithClient } from "@/test/render";
import { SummaryView } from "./summary-view";

vi.mock("recharts", () => import("@/test/recharts-stub"));

describe("SummaryView", () => {
  it("marks a minus month with the text label MINUS and the danger style", async () => {
    renderWithClient(<SummaryView />);
    const table = await screen.findByRole("table", { name: "Ringkasan per bulan" });
    const row = within(table).getByRole("row", { name: /Januari 2027/ });
    const label = within(row).getByText("MINUS");
    expect(label).toHaveClass("text-danger");
    // Saldo utama and Total aset carry the same figure while there is no savings.
    for (const cell of within(row).getAllByText("-Rp1.480.000", { selector: "span" })) expect(cell).toHaveClass("text-danger");
    expect(row).toHaveClass("bg-danger-soft");
    expect(within(table).getByRole("row", { name: /Desember 2026/ })).not.toHaveClass("bg-danger-soft");
  });

  it("shows full Rupiah in the table and the per-platform breakdown", async () => {
    renderWithClient(<SummaryView />);
    const table = await screen.findByRole("table", { name: "Ringkasan per bulan" });
    expect(within(table).getByRole("row", { name: /Desember 2026/ })).toHaveTextContent("Rp15.000.000");
    expect(await screen.findByText("Paylater A")).toBeInTheDocument();
    expect(screen.getAllByText("-Rp2.650.000").length).toBeGreaterThan(0);
  });

  it("shows the Join Plan column only when some month has a Join Plan balance", async () => {
    const withJoinPlan = (joinPlan: number) =>
      http.get("*/api/summary", () =>
        HttpResponse.json({
          mode: "proyeksi", currentMonth: "2026-12", rangeStart: "2026-12", rangeEnd: "2026-12", bufferMinimum: 0,
          rows: [{ bulan: "2026-12", masuk: 100, keluar: 40, sisa: 60, saldo: 800, status: "aman", realisasiSisa: null, selisihRealisasiRencana: null, mutasiTabungan: 0, tabungan: 0, mutasiJoinPlan: joinPlan, joinPlan, totalAset: 800 + joinPlan, sisaCicilan: 0, platforms: [] }],
        }),
      );
    server.use(withJoinPlan(1_500_000));
    const { unmount } = renderWithClient(<SummaryView />);
    const table = await screen.findByRole("table", { name: "Ringkasan per bulan" });
    expect(within(table).getByRole("columnheader", { name: "Join Plan" })).toBeInTheDocument();
    expect(within(table).getByRole("row", { name: /Desember 2026/ })).toHaveTextContent("Rp1.500.000");
    unmount();

    server.use(withJoinPlan(0));
    renderWithClient(<SummaryView />);
    const plain = await screen.findByRole("table", { name: "Ringkasan per bulan" });
    expect(within(plain).queryByRole("columnheader", { name: "Join Plan" })).not.toBeInTheDocument();
  });

  it("refetches with the chosen mode and range", async () => {
    const urls: string[] = [];
    server.use(
      http.get("*/api/summary", ({ request }) => {
        urls.push(request.url);
        return HttpResponse.json({ mode: "rencana", currentMonth: "2026-12", rangeStart: "2026-12", rangeEnd: "2026-12", bufferMinimum: 500000, rows: [] });
      }),
    );
    const user = userEvent.setup();
    renderWithClient(<SummaryView />);
    await waitFor(() => expect(urls.length).toBe(1));
    expect(new URL(urls[0]).searchParams.get("mode")).toBe("proyeksi");

    await user.click(screen.getByRole("radio", { name: "Rencana" }));
    await waitFor(() => expect(urls.length).toBe(2));
    expect(new URL(urls[1]).searchParams.get("mode")).toBe("rencana");
    expect(screen.getByRole("radio", { name: "Rencana" })).toBeChecked();

    await user.click(screen.getByRole("radio", { name: "Realisasi" }));
    await waitFor(() => expect(urls.length).toBe(3));
    expect(new URL(urls[2]).searchParams.get("mode")).toBe("realisasi");
  });

  it("sends from/to and blocks an inverted range", async () => {
    const urls: string[] = [];
    server.use(
      http.get("*/api/summary", ({ request }) => {
        urls.push(request.url);
        return HttpResponse.json({ mode: "proyeksi", currentMonth: "2026-12", rangeStart: "2027-02", rangeEnd: "2027-06", bufferMinimum: 500000, rows: [] });
      }),
    );
    const user = userEvent.setup();
    renderWithClient(<SummaryView />);
    await screen.findByText("Tidak ada bulan pada rentang ini");
    const sampai = screen.getByLabelText("Sampai");
    await chooseMonth(user, sampai, "2027-06");
    await waitFor(() => expect(urls.some((u) => new URL(u).searchParams.get("to") === "2027-06")).toBe(true));

    const before = urls.length;
    await chooseMonth(user, screen.getByLabelText("Dari"), "2027-09");
    expect(await screen.findByText("Bulan awal tidak boleh setelah bulan akhir.")).toBeInTheDocument();
    expect(urls.length).toBe(before);
  });

  it("shows an error with retry when the request fails", async () => {
    server.use(http.get("*/api/summary", () => new HttpResponse(null, { status: 500 })));
    renderWithClient(<SummaryView />);
    expect(await screen.findByText("Summary belum bisa dimuat")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Coba lagi" })).toBeEnabled();
  });
});
