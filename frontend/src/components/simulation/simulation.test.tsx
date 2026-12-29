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

const NONE = { pemasukan: 0, pemasukan_tambahan: 0, biaya_tetap: 0, pengeluaran_rutin: 0, cicilan_utang: 0 };

function result(over: Partial<ScenarioResult> = {}): ScenarioResult {
  return {
    months: [
      { bulan: "2026-12", masuk: 1, keluar: 1, saldo: 13085345, status: "aman", byJenis: { pemasukan: 0, pemasukan_tambahan: 1, biaya_tetap: 0, pengeluaran_rutin: 0, cicilan_utang: 1 }, lines: [], terbayar: NONE, penyesuaian: 0, keTabungan: 0 },
      { bulan: "2027-01", masuk: 1, keluar: 1, saldo: -1480000, status: "minus", byJenis: { pemasukan: 0, pemasukan_tambahan: 0, biaya_tetap: 0, pengeluaran_rutin: 0, cicilan_utang: 1 }, lines: [], terbayar: NONE, penyesuaian: 0, keTabungan: 0 },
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
            { label: "Kelepasan", jenis: "pengeluaran_rutin" as const, nominal: 1000000, source: "scenario" as const },
          ] }
        : m,
    );
    server.use(http.post("*/api/simulations/run", () => HttpResponse.json({ results: [result({ months })] })));
    const { user } = setup();
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    expect((await screen.findAllByText("termasuk Rp1.500.000 baru")).length).toBeGreaterThan(0);
    expect(screen.getAllByText("termasuk Rp1.000.000 kelepasan").length).toBeGreaterThan(0);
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

  it("orders the monthly table like Rencana and shows what is already paid", async () => {
    const base = result();
    const months = base.months.map((m, i) =>
      i === 0 ? { ...m, byJenis: { ...m.byJenis, pemasukan: 6000000, cicilan_utang: 5000000, biaya_tetap: 2000000, pengeluaran_rutin: 4000000 }, lines: [
        { label: "Kos", jenis: "biaya_tetap" as const, nominal: 2000000, source: "platform" as const },
        { label: "Biaya hidup", jenis: "pengeluaran_rutin" as const, nominal: 3000000, source: "platform" as const },
        { label: "Kelepasan", jenis: "pengeluaran_rutin" as const, nominal: 1000000, source: "scenario" as const },
      ], terbayar: { ...NONE, cicilan_utang: 3000000, pengeluaran_rutin: 2000000 }, penyesuaian: -920635 } : m,
    );
    server.use(http.post("*/api/simulations/run", () => HttpResponse.json({ results: [result({ months })] })));
    const { user } = setup();
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    const table = await screen.findByRole("table");
    expect(within(table).getAllByRole("columnheader").map((h) => h.textContent)).toEqual([
      "Bulan", "Pemasukan", "Cicilan utang", "Biaya tetap", "Sisa bulan itu", "Pengeluaran rutin", "Pemasukan tambahan", "Saldo akhir", "Status",
    ]);
    const row = within(table).getAllByRole("row")[1];
    expect(row).toHaveTextContent("terbayar Rp3.000.000");
    expect(row).toHaveTextContent("sisa Rp2.000.000");
    expect(row).toHaveTextContent("terbayar Rp2.000.000");
    // Salary minus instalments and rent; living costs and slips are left out.
    expect(within(row).getByText("setelah biaya tetap Rp2.000.000").closest("td")).toHaveTextContent("-Rp1.000.000");
    expect(row).toHaveTextContent("penyesuaian -Rp920.635");
  });

  it.each([
    ["both are below zero", 0, -1480000, true, []],
    ["only the balance is", 5000000, -1480000, false, ["-Rp1.480.000"]],
    ["only the month itself is", 0, 3000000, false, []],
  ] as const)("reddens the row or just the balance when %s", async (_, pemasukan, saldo, wholeRow, cells) => {
    const [first, second] = result().months;
    const months = [first, { ...second, saldo, status: saldo < 0 ? ("minus" as const) : ("aman" as const), byJenis: { ...NONE, pemasukan, cicilan_utang: 1000000 } }];
    server.use(http.post("*/api/simulations/run", () => HttpResponse.json({ results: [result({ months })] })));
    const { user } = setup();
    await ready();
    await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
    await screen.findByRole("columnheader", { name: "Sisa bulan itu" });
    const row = within(screen.getByRole("table")).getAllByRole("row")[2];
    expect(row.classList.contains("bg-danger-soft")).toBe(wholeRow);
    expect(within(row).getAllByRole("cell").filter((c) => c.classList.contains("bg-danger-soft")).map((c) => c.textContent)).toEqual(cells);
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

  describe("loan advice", () => {
    async function ask(user: ReturnType<typeof userEvent.setup>) {
      await user.type(screen.getByLabelText("Pokok contoh"), "6000000");
      await user.type(screen.getByLabelText("Uang cair contoh"), "5940000");
      await user.type(screen.getByLabelText("Cicilan contoh per bulan"), "725150");
      await user.click(screen.getByRole("button", { name: "Hitung saran" }));
    }

    it("suggests the smallest loan with the buffer and slips counted in, and opens it as a scenario", async () => {
      const search: Record<string, unknown>[] = [];
      const runs: ScenarioInput[][] = [];
      const low = result({ saldoTerendah: { bulan: "2027-01", saldo: -4442505 } });
      server.use(
        http.post("*/api/simulations/minimal-principal", async ({ request }) => {
          search.push((await request.json()) as Record<string, unknown>);
          return HttpResponse.json({ found: true, pokok: 6100000, cair: 6039000, cicilan: 737236, saldoTerendah: { bulan: "2027-01", saldo: 1596495 }, checked: 62 });
        }),
        http.post("*/api/simulations/run", async ({ request }) => {
          const { scenarios } = (await request.json()) as { scenarios: ScenarioInput[] };
          runs.push(scenarios);
          return HttpResponse.json({ results: scenarios.map((s) => (s.loans.length ? result({ saldoTerendah: { bulan: "2027-01", saldo: 1596495 } }) : low)) });
        }),
      );
      const { user } = setup();
      await ready();
      expect(screen.getByLabelText("Buffer yang disisakan")).toHaveValue("1.500.000");
      await user.type(screen.getByLabelText("Perkiraan kelepasan per bulan"), "200000");
      await ask(user);
      expect(await screen.findByText("Pinjam sekitar Rp6.100.000")).toBeInTheDocument();
      expect(search[0]).toMatchObject({ buffer: 1500000, scenario: { extraExpense: [{ bulan: "2026-12", nominal: 200000 }, { bulan: "2027-01", nominal: 200000 }] } });
      expect(runs[1]).toHaveLength(2);
      expect(screen.getByText("Rp737.236 × 12 bulan")).toBeInTheDocument();
      expect(screen.getByText("Rp2.807.832")).toBeInTheDocument();

      await user.click(screen.getByRole("button", { name: "Buka sebagai skenario" }));
      expect(screen.getAllByRole("tab").map((t) => t.textContent)).toEqual(["Saran pinjaman"]);
      expect(screen.getByLabelText("Pokok")).toHaveValue("6.100.000");
      expect(screen.getByLabelText("Uang cair")).toHaveValue("6.039.000");
      await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
      await waitFor(() => expect(runs).toHaveLength(3));
      expect(runs[2][0].extraExpense).toEqual(runs[1][1].extraExpense);
      expect(runs[2][0].extraExpense).toHaveLength(2);
      await user.click(screen.getByRole("button", { name: "Salin dari Saran pinjaman" }));
      expect(screen.getByLabelText("Pokok contoh")).toHaveValue("6.100.000");
      expect(screen.queryByText("Pinjam sekitar Rp6.100.000")).not.toBeInTheDocument();
    });

    it("leaves out unticked extra income, also in the opened scenario", async () => {
      const search: { scenario: ScenarioInput }[] = [];
      const runs: ScenarioInput[][] = [];
      server.use(
        http.post("*/api/simulations/minimal-principal", async ({ request }) => {
          search.push((await request.json()) as { scenario: ScenarioInput });
          return HttpResponse.json({ found: true, pokok: 6100000, cair: 6039000, cicilan: 737236, saldoTerendah: { bulan: "2027-01", saldo: 1596495 }, checked: 62 });
        }),
        http.post("*/api/simulations/run", async ({ request }) => {
          const { scenarios } = (await request.json()) as { scenarios: ScenarioInput[] };
          runs.push(scenarios);
          return HttpResponse.json({ results: scenarios.map(() => result()) });
        }),
      );
      const { user } = setup();
      await ready();
      const thr = await screen.findByRole("checkbox", { name: "Hitung THR" });
      expect(thr).toBeChecked();
      expect(screen.queryByRole("checkbox", { name: /Hitung Cair Pinjaman/ })).not.toBeInTheDocument();
      await user.click(thr);
      await ask(user);
      expect(await screen.findByText("Dihitung tanpa THR.")).toBeInTheDocument();
      const without = [{ platformId: "p-thr", bulan: "2027-03", nominal: 0 }];
      expect(search[0].scenario.overrides).toEqual(without);
      expect(runs[1].map((s) => s.overrides)).toEqual([without, without]);

      await user.click(screen.getByRole("button", { name: "Buka sebagai skenario" }));
      await user.click(screen.getByRole("button", { name: "Hitung simulasi" }));
      await waitFor(() => expect(runs).toHaveLength(3));
      expect(runs[2][0].overrides).toEqual(without);
      await user.click(screen.getByRole("checkbox", { name: "Hitung THR" }));
      expect(screen.queryByText("Dihitung tanpa THR.")).not.toBeInTheDocument();
    });

    it.each([
      [{ found: true, pokok: 0, cair: 0, cicilan: 0, saldoTerendah: { bulan: "2027-01", saldo: 2000000 }, checked: 1 }, "Tidak perlu pinjam"],
      [{ found: false, pokok: null, cair: null, cicilan: null, saldoTerendah: null, checked: 1001 }, "Satu pinjaman dengan syarat ini tidak menyelesaikannya."],
    ])("says so when no loan is needed or none is enough", async (answer, text) => {
      server.use(http.post("*/api/simulations/minimal-principal", () => HttpResponse.json(answer)));
      const { user } = setup();
      await ready();
      await user.click(screen.getByRole("button", { name: "Hitung saran" }));
      expect(screen.getByText(/Isi pokok, uang cair, dan cicilan/)).toBeInTheDocument();
      await ask(user);
      expect(await screen.findByText(text)).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Buka sebagai skenario" })).not.toBeInTheDocument();
    });
  });

  it("compares the scenarios as soon as two hold an offer, then shows each result under its own tab", async () => {
    const safe = result({ saldoTerendah: { bulan: "2027-01", saldo: 2000000 }, biayaPerPinjaman: [{ nama: "Pinjaman Skenario A", biaya: 12000000 }] });
    server.use(http.post("*/api/simulations/run", () => HttpResponse.json({ results: [result(), safe] })));
    const { user } = setup();
    await ready();
    async function offer(nama: string, cair: string, cicilan: string) {
      await user.clear(screen.getByLabelText("Nama skenario"));
      await user.type(screen.getByLabelText("Nama skenario"), nama);
      await chooseOption(user, screen.getByLabelText("Pinjaman baru"), /bank|aplikasi|institusi/i);
      await user.type(screen.getByLabelText("Pokok"), "20000000");
      await user.type(screen.getByLabelText("Uang cair"), cair);
      await user.type(screen.getByLabelText("Cicilan per bulan"), cicilan);
    }
    await offer("Kredivo", "12000000", "1500000");
    expect(screen.queryByRole("region", { name: "Perbandingan biaya" })).not.toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Tambah skenario" }));
    await offer("SpayLater", "18000000", "2000000");

    let box = within(screen.getByRole("region", { name: "Perbandingan biaya" }));
    expect(box.getByText("Semua tawaran sama biayanya.")).toBeInTheDocument();
    expect(box.getByText("1 sampai 11 bulan: SpayLater paling murah")).toBeInTheDocument();
    expect(box.getByText("13 bulan atau lebih: Kredivo paling murah")).toBeInTheDocument();
    expect(box.getByText(/Uang cairnya tidak sama/)).toBeInTheDocument();
    await user.clear(screen.getByLabelText("Tenor (bulan)"));
    await user.type(screen.getByLabelText("Tenor (bulan)"), "10");
    box = within(screen.getByRole("region", { name: "Perbandingan biaya" }));
    expect(box.getByText("SpayLater paling murah, hemat Rp4.000.000 dari pilihan berikutnya.")).toBeInTheDocument();
    expect(box.queryByText(/Kalau tenornya lain/)).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Hitung 2 skenario" }));
    const tabs = within(await screen.findByRole("tablist", { name: "Hasil per skenario" }));
    expect(tabs.getByRole("tab", { name: "SpayLater, paling aman" })).toHaveAttribute("aria-selected", "true");
    expect(screen.getAllByRole("article")).toHaveLength(1);
    await user.click(tabs.getByRole("tab", { name: "Kredivo" }));
    expect(screen.getByRole("article", { name: "Hasil Kredivo" })).toBeInTheDocument();
    expect(screen.queryByRole("article", { name: "Hasil SpayLater" })).not.toBeInTheDocument();
    expect(screen.getByRole("table", { name: /Kredivo/ })).toBeInTheDocument();
    expect(screen.getByText("Kredivo paling murah, tapi SpayLater paling aman: saldo terendahnya paling tinggi.")).toBeInTheDocument();
    expect(await screen.findByRole("img", { name: "Grafik saldo per bulan Kredivo, SpayLater" })).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Grafik saldo per bulan Kredivo" })).toBeInTheDocument();
    const summary = screen.getByRole("table", { name: "Ringkasan perbandingan skenario" });
    expect(within(summary).getAllByRole("row")[2]).toHaveTextContent(/SpayLater.*Rp12.000.000.*Rp2.000.000/);
  }, 15_000);
});
