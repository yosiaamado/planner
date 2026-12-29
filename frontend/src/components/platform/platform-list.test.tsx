import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { resetMockState } from "@/mocks/handlers/state";
import { server } from "@/mocks/server";
import { chooseOption } from "@/test/pickers";
import { renderWithClient } from "@/test/render";
import { PlatformFormSheet } from "./platform-form-sheet";
import { PlatformList } from "./platform-list";

beforeEach(() => resetMockState());

describe("PlatformList", () => {
  it("saves a due day for a bill platform and removes it when emptied", async () => {
    const bodies: Record<string, unknown>[] = [];
    server.use(http.put("*/api/platforms/:id", async ({ request }) => {
      bodies.push((await request.json()) as Record<string, unknown>);
      return HttpResponse.json(platform);
    }));
    const platform = { id: "p-x", name: "Kredivo", jenis: "cicilan_utang" as const, aliases: [], isActive: true, sortOrder: 1, warna: null, catatan: null, hasData: true, recentUseCount: 0, tanggalJatuhTempo: 5 };
    const user = userEvent.setup();
    const { unmount } = renderWithClient(<PlatformFormSheet open onOpenChange={() => {}} platform={platform} />);
    const field = await screen.findByLabelText("Tanggal jatuh tempo (opsional)");
    expect(field).toHaveValue("5");
    await user.clear(field);
    await user.type(field, "45");
    expect(field).toHaveValue("4");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(bodies.at(-1)).toMatchObject({ tanggalJatuhTempo: 4 }));
    unmount();
    renderWithClient(<PlatformFormSheet open onOpenChange={() => {}} platform={platform} />);
    await user.clear(await screen.findByLabelText("Tanggal jatuh tempo (opsional)"));
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(bodies.at(-1)).toMatchObject({ tanggalJatuhTempo: 0 }));
  });

  it("groups by jenis and hides archived platforms until toggled", async () => {
    const user = userEvent.setup();
    renderWithClient(<PlatformList />);
    expect(await screen.findByText("Paylater A")).toBeInTheDocument();
    expect(screen.queryByText("Paylater Lama")).not.toBeInTheDocument();
    await user.click(screen.getByLabelText("Tampilkan yang diarsipkan"));
    expect(await screen.findByText("Paylater Lama")).toBeInTheDocument();
    expect(screen.getByText("Diarsipkan")).toBeInTheDocument();
  });

  it("creates a platform with parsed aliases", async () => {
    const user = userEvent.setup();
    let body: unknown;
    server.use(
      http.post("*/api/platforms", async ({ request }) => {
        body = await request.json();
        return HttpResponse.json({ id: "p-new", name: "Paylater G", jenis: "cicilan_utang", aliases: ["PG", "Paylater G Pro"], isActive: true, sortOrder: 9, warna: null, catatan: null, hasData: false, recentUseCount: 0 }, { status: 201 });
      }),
    );
    renderWithClient(<PlatformList />);
    await user.click(await screen.findByRole("button", { name: "Tambah platform" }));
    const dialog = await screen.findByRole("dialog");
    await user.type(within(dialog).getByLabelText("Nama"), "Paylater G");
    await user.type(within(dialog).getByLabelText("Alias (opsional)"), "PG, Paylater G Pro, PG");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(body).toEqual({ name: "Paylater G", jenis: "cicilan_utang", aliases: ["PG", "Paylater G Pro"], warna: null, catatan: null }));
  });

  it("saves a new fixed cost with its amount in one request", async () => {
    const user = userEvent.setup();
    const bodies: Record<string, unknown>[] = [];
    server.use(http.post("*/api/fixed-costs", async ({ request }) => {
      bodies.push((await request.json()) as Record<string, unknown>);
      return HttpResponse.json({ platformId: "p-new", name: "Internet", nominal: 350_000, berikutnya: null, tanggalJatuhTempo: null }, { status: 201 });
    }));
    renderWithClient(<PlatformFormSheet open onOpenChange={() => {}} />);
    await user.type(await screen.findByLabelText("Nama"), "Internet");
    expect(screen.queryByLabelText("Nominal per bulan")).not.toBeInTheDocument();
    await chooseOption(user, screen.getByLabelText("Jenis"), "Biaya tetap");
    await waitFor(() => expect(screen.getByLabelText("Mulai bulan")).toHaveTextContent(/\d{4}/));
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByText("Isi nominal yang valid.")).toBeInTheDocument();
    expect(bodies).toHaveLength(0);
    await user.type(screen.getByLabelText("Nominal per bulan"), "350000");
    await user.type(screen.getByLabelText("Alias (opsional)"), "Wifi");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(bodies).toHaveLength(1));
    expect(bodies[0]).toMatchObject({ name: "Internet", nominal: 350_000, aliases: ["Wifi"], mulai: expect.stringMatching(/^\d{4}-\d{2}$/) });
    expect(bodies[0]).not.toHaveProperty("jenis");
  });

  it("shows server errors per field and keeps the input", async () => {
    const user = userEvent.setup();
    renderWithClient(<PlatformList />);
    await user.click(await screen.findByRole("button", { name: "Tambah platform" }));
    const dialog = await screen.findByRole("dialog");
    await user.type(within(dialog).getByLabelText("Nama"), "paylater a");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    expect(await within(dialog).findByText(/Nama sudah dipakai platform lain/)).toBeInTheDocument();
    expect(within(dialog).getByLabelText("Nama")).toHaveValue("paylater a");

    await user.clear(within(dialog).getByLabelText("Nama"));
    await user.type(within(dialog).getByLabelText("Nama"), "Baru");
    await user.type(within(dialog).getByLabelText("Alias (opsional)"), "Paylater B");
    await user.click(within(dialog).getByRole("button", { name: "Simpan" }));
    expect(await within(dialog).findByText('Alias "Paylater B" sudah dipakai platform lain.')).toBeInTheDocument();
  });

  it("archives with an undo action and refuses delete for platforms with data", async () => {
    const user = userEvent.setup();
    renderWithClient(<PlatformList />);
    await user.click(await screen.findByRole("button", { name: "Arsipkan Kos" }));
    await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Arsipkan" }));
    await waitFor(() => expect(screen.queryByText("Kos")).not.toBeInTheDocument());

    await user.click(screen.getByRole("button", { name: "Ubah Paylater A" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).queryByRole("button", { name: "Hapus platform" })).not.toBeInTheDocument();
    expect(within(dialog).getByText(/tidak bisa dihapus/)).toBeInTheDocument();
  });

  it("asks for confirmation before archiving and Batal sends no request", async () => {
    const user = userEvent.setup();
    const calls: string[] = [];
    server.events.removeAllListeners();
    server.events.on("request:start", ({ request }) => {
      if (request.method !== "GET") calls.push(`${request.method} ${new URL(request.url).pathname}`);
    });
    renderWithClient(<PlatformList />);
    await user.click(await screen.findByRole("button", { name: "Arsipkan Kos" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByRole("heading", { name: "Arsipkan Kos?" })).toBeInTheDocument();
    expect(within(dialog).getByText("Rencana bulan ini dan ke depan yang belum ada realisasinya akan dihapus. Histori bulan lalu tetap ada di Ringkasan.")).toBeInTheDocument();
    await user.click(within(dialog).getByRole("button", { name: "Batal" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(calls).toEqual([]);
    expect(screen.getByText("Kos")).toBeInTheDocument();
  });

  it("archiving refreshes living-cost and daily queries", async () => {
    const user = userEvent.setup();
    const { client } = renderWithClient(<PlatformList />);
    const spy = vi.spyOn(client, "invalidateQueries");
    await user.click(await screen.findByRole("button", { name: "Arsipkan Kos" }));
    await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Arsipkan" }));
    await waitFor(() => expect(spy).toHaveBeenCalledWith({ queryKey: ["living-cost"] }));
    expect(spy).toHaveBeenCalledWith({ queryKey: ["daily"] });
  });

  it("shows PLATFORM_IN_USE in the confirm and keeps the platform active", async () => {
    const user = userEvent.setup();
    server.use(
      http.post("*/api/platforms/*/archive", () =>
        HttpResponse.json({ status: 409, code: "PLATFORM_IN_USE", detail: "Platform masih dipakai pinjaman yang berjalan. Selesaikan atau hapus pinjamannya dulu." }, { status: 409, headers: { "Content-Type": "application/problem+json" } }),
      ),
    );
    renderWithClient(<PlatformList />);
    await user.click(await screen.findByRole("button", { name: "Arsipkan Kos" }));
    const dialog = await screen.findByRole("dialog");
    await user.click(within(dialog).getByRole("button", { name: "Arsipkan" }));
    expect(await within(dialog).findByRole("alert")).toHaveTextContent("Platform masih dipakai pinjaman yang berjalan.");
    expect(screen.getByText("Kos")).toBeInTheDocument();
  });

  it("deletes an unused platform after confirmation and surfaces PLATFORM_IN_USE", async () => {
    const user = userEvent.setup();
    server.use(
      http.get("*/api/platforms", () =>
        HttpResponse.json([{ id: "p-x", name: "Kosong", jenis: "cicilan_utang", aliases: [], isActive: true, sortOrder: 1, warna: null, catatan: null, hasData: false, recentUseCount: 0 }]),
      ),
      http.delete("*/api/platforms/p-x", () =>
        HttpResponse.json({ status: 409, code: "PLATFORM_IN_USE", detail: "Platform masih dipakai." }, { status: 409, headers: { "Content-Type": "application/problem+json" } }),
      ),
    );
    renderWithClient(<PlatformList />);
    await user.click(await screen.findByRole("button", { name: "Ubah Kosong" }));
    const dialog = await screen.findByRole("dialog");
    await user.click(within(dialog).getByRole("button", { name: "Hapus platform" }));
    await user.click(within(dialog).getByRole("button", { name: "Ya, hapus" }));
    expect(await within(dialog).findByRole("alert")).toHaveTextContent("Platform masih dipakai.");
  });
});
