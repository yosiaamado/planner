import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { ScenarioInput, ScenarioResult } from "@/lib/api/simulation";
import { resetSimulationMock } from "@/mocks/handlers/simulation";
import { server } from "@/mocks/server";
import { chooseOption } from "@/test/pickers";
import { renderWithClient } from "@/test/render";
import { SimulationView } from "./simulation-view";

vi.mock("recharts", () => import("@/test/recharts-stub"));

const LOANS = [
  { id: "l-1", nama: "Pinjaman 15 jt", tipe: "institusi", status: "aktif", cair: 15000000 },
  { id: "l-2", nama: "Pinjaman pribadi 3 jt", tipe: "pribadi", status: "rencana", cair: 3000000 },
];

function result(over: Partial<ScenarioResult> = {}): ScenarioResult {
  return {
    months: [
      { bulan: "2026-12", masuk: 1, keluar: 1, saldo: 13085345, status: "aman", byJenis: { pemasukan: 0, pemasukan_tambahan: 1, pengeluaran_rutin: 0, cicilan_utang: 1 }, lines: [] },
      { bulan: "2027-01", masuk: 1, keluar: 1, saldo: -1480000, status: "minus", byJenis: { pemasukan: 0, pemasukan_tambahan: 0, pengeluaran_rutin: 0, cicilan_utang: 1 }, lines: [] },
    ],
    saldoTerendah: { bulan: "2027-01", saldo: -1480000 },
    bulanMinus: 1,
    bulanDiBawahBuffer: 0,
    totalBiayaUtang: 11681818,
    biayaPerPinjaman: [{ nama: "Pinjaman Skenario A", biaya: 11681818 }],
    cicilan: [{ nama: "Pinjaman Skenario A", cicilanPerBulan: 2500000, persenGaji: 0.2 }],
    saldoAkhir: { bulan: "2027-01", saldo: -1480000 },
    loans: [{ nama: "Pinjaman Skenario A", pokok: 20000000, cair: 14500000, cicilan: 2500000 }],
    ...over,
  };
}

function setup() {
  server.use(http.get("*/api/loans", () => HttpResponse.json({ items: LOANS, totals: { biayaUtangAktif: 10400000 } })));
  return { user: userEvent.setup(), ...renderWithClient(<SimulationView />) };
}

async function fillScale(user: ReturnType<typeof userEvent.setup>, pokok?: string) {
  await chooseOption(user, screen.getByLabelText("Pinjaman baru"), "Perkirakan dari penawaran yang ada");
  await user.type(screen.getByLabelText("Pokok acuan"), "16000000");
  await user.type(screen.getByLabelText("Cair acuan"), "15000000");
  await user.type(screen.getByLabelText("Cicilan acuan"), "1500000");
  if (pokok) await user.type(screen.getByLabelText("Pokok yang dicoba"), pokok);
}

async function ready() {
  await waitFor(() => expect(screen.getByRole("button", { name: /^Hitung (simulasi|d+ skenario)/ })).toBeEnabled());
}

beforeEach(() => {
  resetSimulationMock();
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-01T03:00:00+07:00"));
});
afterEach(() => vi.useRealTimers());

describe("SimulationView", () => {
  it("allows at most 4 scenarios", async () => {
    const { user } = setup();
    const add = screen.getByRole("button", { name: "Tambah skenario" });
    await user.click(add);
    await user.click(add);
    await user.click(add);
    expect(screen.getAllByRole("tab")).toHaveLength(4);
    expect(add).toBeDisabled();
    expect(screen.getByText(/Maksimal 4 skenario/)).toBeInTheDocument();
  });

  it("posts the scale object and renders the resolved cair from the response", async () => {
    const bodies: { scenarios: ScenarioInput[] }[] = [];
    server.use(
      http.post("*/api/simulations/run", async ({ request }) => {
        bodies.push((await request.json()) as { scenarios: ScenarioInput[] });
        return HttpResponse.json({ results: [result()] });
      }),
    );
    const { user } = setup();
    await fillScale(user, "20000000");
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));

    const card = await screen.findByRole("article", { name: "Hasil Skenario A" });
    expect(within(card).getByText("Rp14.500.000")).toBeInTheDocument();
    expect(bodies).toHaveLength(1);
    expect(bodies[0].scenarios[0].loans[0]).toMatchObject({
      tipe: "institusi",
      pokok: 20000000,
      scale: { refPokok: 16000000, refCair: 15000000, refCicilan: 1500000 },
      tenorBulan: 12,
    });
    expect(within(card).getByText("MINUS")).toHaveClass("text-danger");
  });

  it("finds the minimal principal and can adopt it", async () => {
    server.use(
      http.post("*/api/simulations/minimal-principal", () =>
        HttpResponse.json({ found: true, pokok: 17000000, cair: 16000000, cicilan: 1600000, saldoTerendah: { bulan: "2027-01", saldo: 600000 }, checked: 35 }),
      ),
    );
    const { user } = setup();
    await fillScale(user);
    await user.click(await screen.findByRole("checkbox", { name: /Pinjaman 15 jt/ }));
    await user.click(screen.getByRole("button", { name: "Cari nominal minimal" }));
    expect(await screen.findByText("Rp17.000.000")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Pakai pokok ini" }));
    expect(screen.getByLabelText("Pokok yang dicoba")).toHaveValue("17.000.000");
  });

  it("explains when no principal is enough", async () => {
    server.use(http.post("*/api/simulations/minimal-principal", () => HttpResponse.json({ found: false, pokok: null, cair: null, cicilan: null, saldoTerendah: null, checked: 201 })));
    const { user } = setup();
    await fillScale(user);
    await user.click(screen.getByRole("button", { name: "Cari nominal minimal" }));
    expect(await screen.findByText(/Tidak ada pokok sampai Rp100\.000\.000/)).toBeInTheDocument();
  });

  it("does not call the API when a scenario is incomplete", async () => {
    let calls = 0;
    server.use(
      http.post("*/api/simulations/run", () => {
        calls += 1;
        return HttpResponse.json({ results: [result()] });
      }),
    );
    const { user } = setup();
    await chooseOption(user, screen.getByLabelText("Pinjaman baru"), "Pinjaman bank atau aplikasi");
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Isi pokok pinjaman.");
    expect(calls).toBe(0);
  });

  it("sends include/exclude loan ids and sends none after they are cleared", async () => {
    const bodies: { scenarios: ScenarioInput[] }[] = [];
    server.use(
      http.post("*/api/simulations/run", async ({ request }) => {
        bodies.push((await request.json()) as { scenarios: ScenarioInput[] });
        return HttpResponse.json({ results: [result({ loans: [] })] });
      }),
    );
    const { user } = setup();
    const planned = await screen.findByRole("checkbox", { name: /Pinjaman pribadi 3 jt/ });
    await user.click(planned);
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    await waitFor(() => expect(bodies).toHaveLength(1));
    expect(bodies[0].scenarios[0].includeLoanIds).toEqual(["l-2"]);

    await user.click(planned);
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    await waitFor(() => expect(bodies).toHaveLength(2));
    expect(bodies[1].scenarios[0].includeLoanIds).toEqual([]);
  });

  it("applies a scenario with the chosen platforms after confirmation", async () => {
    const bodies: unknown[] = [];
    server.use(
      http.post("*/api/simulations/run", () => HttpResponse.json({ results: [result()] })),
      http.post("*/api/simulations/apply", async ({ request }) => {
        bodies.push(await request.json());
        return HttpResponse.json({ createdLoanIds: ["l-9"], cancelledLoanIds: [] }, { status: 201 });
      }),
    );
    const { user } = setup();
    await fillScale(user, "20000000");
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    await user.click(await screen.findByRole("button", { name: "Terapkan Skenario A" }));
    const dialog = await screen.findByRole("dialog");
    expect(bodies).toHaveLength(0);
    await user.click(within(dialog).getByRole("button", { name: "Terapkan sebagai pinjaman aktif" }));
    await waitFor(() => expect(bodies).toHaveLength(1));
    expect(bodies[0]).toMatchObject({ loanIndexes: [0], cancelExcludedLoans: false, scenario: { loans: [{ platformCairId: "p-cair", platformCicilanId: "p-paylater-a" }] } });
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  });

  it("says how much of a month's instalments comes from the new loan", async () => {
    const base = result();
    const months = base.months.map((m, i) =>
      i === 1
        ? { ...m, byJenis: { ...m.byJenis, cicilan_utang: 3500000 }, lines: [
            { label: "Kredivo", jenis: "cicilan_utang" as const, nominal: 2000000, source: "platform" as const },
            { label: "Pinjaman baru", jenis: "cicilan_utang" as const, nominal: 1500000, source: "scenario" as const },
          ] }
        : m,
    );
    server.use(http.post("*/api/simulations/run", () => HttpResponse.json({ results: [result({ months })] })));
    const { user } = setup();
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    expect((await screen.findAllByText("termasuk Rp1.500.000 baru")).length).toBeGreaterThan(0);
  });

  it.each(["institusi", "skala", "pribadi"] as const)("saves a %s scenario and loads it back into the form", async (kind) => {
    const { user, unmount } = setup();
    await ready();
    await user.clear(screen.getByLabelText("Nama skenario"));
    await user.type(screen.getByLabelText("Nama skenario"), "SpayLater");
    if (kind === "skala") {
      await fillScale(user, "6000000");
    } else if (kind === "institusi") {
      await chooseOption(user, screen.getByLabelText("Pinjaman baru"), /bank|aplikasi|institusi/i);
      await user.type(screen.getByLabelText("Pokok"), "6000000");
      await user.type(screen.getByLabelText("Uang cair"), "5940000");
      await user.type(screen.getByLabelText("Cicilan per bulan"), "725150");
    } else {
      await chooseOption(user, screen.getByLabelText("Pinjaman baru"), /teman|orang|pribadi/i);
      await user.type(screen.getByLabelText("Jumlah diterima"), "6000000");
      await user.type(screen.getByLabelText("Total dikembalikan"), "6000000");
    }
    const kindText = screen.getByLabelText("Pinjaman baru").textContent;
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    await user.click(await screen.findByRole("button", { name: "Simpan SpayLater" }));
    await screen.findByRole("button", { name: "Muat SpayLater" });
    unmount();

    renderWithClient(<SimulationView />);
    await ready();
    await user.click(await screen.findByRole("button", { name: "Muat SpayLater" }));
    // The blank scenario of a fresh page is replaced; a second load is added next to the first.
    expect(screen.getAllByRole("tab").map((t) => t.textContent)).toEqual(["SpayLater"]);
    expect(screen.getByLabelText("Pinjaman baru")).toHaveTextContent(kindText ?? "");
    expect(screen.getAllByDisplayValue("6.000.000").length).toBeGreaterThan(0);
    await user.click(screen.getByRole("button", { name: "Muat SpayLater" }));
    expect(screen.getAllByRole("tab")).toHaveLength(2);
  });

  it("marks results as outdated once inputs change", async () => {
    server.use(http.post("*/api/simulations/run", () => HttpResponse.json({ results: [result({ loans: [] })] })));
    const { user } = setup();
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    await screen.findByRole("article", { name: "Hasil Skenario A" });
    await user.type(screen.getByLabelText("Nama skenario"), " baru");
    expect(await screen.findByText(/Isian berubah sejak hitungan terakhir/)).toBeInTheDocument();
  });

  it("compares two offers and says where the cheapest one changes", async () => {
    const { user } = setup();
    await user.type(screen.getByLabelText("Uang cair A"), "12000000");
    await user.type(screen.getByLabelText("Cicilan A per bulan"), "1500000");
    await user.type(screen.getByLabelText("Uang cair B"), "18000000");
    await user.type(screen.getByLabelText("Cicilan B per bulan"), "2000000");
    await user.click(screen.getByRole("button", { name: "Bandingkan" }));
    expect(await screen.findByText("Semua penawaran sama biayanya.")).toBeInTheDocument();
    expect(screen.getByText("1 sampai 11 bulan: B paling murah")).toBeInTheDocument();
    expect(screen.getByText("13 bulan atau lebih: A paling murah")).toBeInTheDocument();

    // A third offer is optional: its form only appears on request and can be removed again.
    expect(screen.queryByRole("group", { name: "Penawaran C" })).not.toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Tambah penawaran" }));
    await user.click(screen.getByRole("button", { name: "Bandingkan" }));
    expect(screen.getByText("Isi uang cair dan cicilan untuk semua penawaran.")).toBeInTheDocument();
    await user.type(screen.getByLabelText("Uang cair C"), "18000000");
    await user.type(screen.getByLabelText("Cicilan C per bulan"), "1900000");
    await user.click(screen.getByRole("button", { name: "Bandingkan" }));
    expect(await screen.findByText("Penawaran C paling murah, hemat Rp1.200.000 dari pilihan berikutnya.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Hapus penawaran C" }));
    expect(screen.queryByRole("group", { name: "Penawaran C" })).not.toBeInTheDocument();
    expect(screen.queryByText(/paling murah, hemat/)).not.toBeInTheDocument();
  });
});
