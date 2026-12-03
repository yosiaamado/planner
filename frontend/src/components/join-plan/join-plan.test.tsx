import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { MORE_NAV } from "@/components/shell/nav-items";
import { makeJoinPlanEntry, JP_BUDI_MEMBER } from "@/mocks/fixtures-join-plans";
import { joinPlanMock, resetJoinPlanMock, seedJoinPlan } from "@/mocks/handlers/join-plans";
import { problem } from "@/mocks/handlers/problem";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { JoinPlanCodeField } from "./join-plan-code-field";
import { JoinPlanDetailView } from "./join-plan-detail";
import { JoinPlanListView } from "./join-plan-list";

const toastSuccess = vi.hoisted(() => vi.fn());
vi.mock("sonner", () => ({ toast: { success: toastSuccess, error: vi.fn() } }));

const push = vi.fn();
const replace = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ push, replace }) }));

beforeEach(() => {
  resetJoinPlanMock();
  push.mockClear();
  replace.mockClear();
});

function captureBodies(path: string) {
  const bodies: Record<string, unknown>[] = [];
  server.events.removeAllListeners();
  server.events.on("request:start", async ({ request }) => {
    if (request.method === "POST" && new URL(request.url).pathname === path) bodies.push((await request.clone().json()) as Record<string, unknown>);
  });
  return bodies;
}

const asMember = (over: Parameters<typeof seedJoinPlan>[0] = {}) => seedJoinPlan({ peranSaya: "anggota", memberIdSaya: JP_BUDI_MEMBER, saldoSaya: 2_000_000, ...over });

describe("Join Plan list", () => {
  it("empty list shows 'Belum ada Join Plan' and the + tile", async () => {
    renderWithClient(<JoinPlanListView />);
    expect(await screen.findByText("Belum ada Join Plan")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Buat Join Plan" })).toBeInTheDocument();
  });

  it("lists plans with progress, role badge and the ended-membership history", async () => {
    seedJoinPlan();
    joinPlanMock.riwayat.push({ nama: "Motor baru", emoji: "🏍️", status: "dikeluarkan", berakhir: "2026-12-03", totalSetor: 2_000_000, totalTarik: 2_000_000 });
    renderWithClient(<JoinPlanListView />);
    const card = await screen.findByRole("link", { name: /Liburan Bali/ });
    expect(card).toHaveAttribute("href", "/join-plan/jp-1");
    expect(card).toHaveTextContent("Rp3.500.000 dari Rp5.000.000");
    expect(card).toHaveTextContent("70%");
    expect(card).toHaveTextContent("Pemilik");
    expect(card).toHaveTextContent("2 anggota");
    expect(screen.getByRole("heading", { name: "Riwayat" })).toBeInTheDocument();
    expect(screen.getByText("Dikeluarkan")).toBeInTheDocument();
  });

  it("create inline form posts and navigates to detail", async () => {
    const user = userEvent.setup();
    const bodies = captureBodies("/api/join-plans");
    renderWithClient(<JoinPlanListView />);
    await user.click(await screen.findByRole("button", { name: "Buat Join Plan" }));
    const form = await screen.findByRole("form", { name: "Buat Join Plan" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(within(form).queryByLabelText("Nama tampilan")).not.toBeInTheDocument();
    await user.type(within(form).getByLabelText("Nama tujuan"), "Dana darurat");
    await user.type(within(form).getByLabelText("Target"), "5000000");
    await user.click(within(form).getByRole("button", { name: "Emoji 🏠" }));
    await user.click(within(form).getByRole("button", { name: "Buat" }));
    await waitFor(() => expect(push).toHaveBeenCalledWith("/join-plan/jp-1"));
    expect(bodies[0]).toMatchObject({ nama: "Dana darurat", target: 5_000_000, emoji: "🏠", targetTanggal: null, warna: null });
    expect(bodies[0]).not.toHaveProperty("namaTampilan");
  });

  it("create with blank me.name shows 'Nama tampilan' and sends namaTampilan", async () => {
    server.use(http.get("*/api/auth/me", () => HttpResponse.json({ user: { id: "u-1", email: "a@example.com", name: "" }, sessionId: "s" })));
    const user = userEvent.setup();
    const bodies = captureBodies("/api/join-plans");
    renderWithClient(<JoinPlanListView />);
    await user.click(await screen.findByRole("button", { name: "Buat Join Plan" }));
    const form = await screen.findByRole("form", { name: "Buat Join Plan" });
    const nameField = await within(form).findByLabelText("Nama tampilan");
    expect(within(form).getByText("Nama ini terlihat oleh anggota lain.")).toBeInTheDocument();
    await user.type(within(form).getByLabelText("Nama tujuan"), "Dana darurat");
    await user.type(within(form).getByLabelText("Target"), "1000000");
    await user.click(within(form).getByRole("button", { name: "Buat" }));
    expect(await within(form).findByText("Nama tampilan wajib diisi.")).toBeInTheDocument();
    expect(bodies).toHaveLength(0);
    await user.type(nameField, "Ani");
    await user.click(within(form).getByRole("button", { name: "Buat" }));
    await waitFor(() => expect(bodies).toHaveLength(1));
    expect(bodies[0]).toMatchObject({ namaTampilan: "Ani" });
  });

  it("400 shows field errors and keeps inputs", async () => {
    server.use(http.post("*/api/join-plans", () => problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: { nama: ["Nama maksimal 60 karakter."], warna: ["Warna harus berformat #RRGGBB."] } })));
    const user = userEvent.setup();
    renderWithClient(<JoinPlanListView />);
    await user.click(await screen.findByRole("button", { name: "Buat Join Plan" }));
    const form = await screen.findByRole("form", { name: "Buat Join Plan" });
    await user.type(within(form).getByLabelText("Nama tujuan"), "Dana darurat");
    await user.type(within(form).getByLabelText("Target"), "5000000");
    await user.click(within(form).getByRole("button", { name: "Buat" }));
    expect(await within(form).findByText("Nama maksimal 60 karakter.")).toBeInTheDocument();
    expect(within(form).getByText("Warna harus berformat #RRGGBB.")).toBeInTheDocument();
    expect(within(form).getByLabelText("Nama tujuan")).toHaveValue("Dana darurat");
    expect(within(form).getByLabelText("Target")).toHaveValue("5.000.000");
    expect(push).not.toHaveBeenCalled();
    // The long form scrolls the first invalid field into view by focusing it.
    expect(within(form).getByLabelText("Nama tujuan")).toHaveFocus();
  });

  it("form-level create error sits right above the buttons", async () => {
    server.use(http.post("*/api/join-plans", () => problem(500, "INTERNAL", "Terjadi kesalahan pada server. Coba lagi.")));
    const user = userEvent.setup();
    renderWithClient(<JoinPlanListView />);
    await user.click(await screen.findByRole("button", { name: "Buat Join Plan" }));
    const form = await screen.findByRole("form", { name: "Buat Join Plan" });
    await user.type(within(form).getByLabelText("Nama tujuan"), "Dana darurat");
    await user.type(within(form).getByLabelText("Target"), "5000000");
    await user.click(within(form).getByRole("button", { name: "Buat" }));
    const alert = await within(form).findByRole("alert");
    expect(alert).toHaveTextContent("Terjadi kesalahan pada server. Coba lagi.");
    expect(alert.compareDocumentPosition(within(form).getByRole("button", { name: "Buat" })) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(within(form).getByRole("group", { name: "Warna" }).compareDocumentPosition(alert) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("code field uppercases and navigates to /gabung/K7MPQ2", async () => {
    const user = userEvent.setup();
    renderWithClient(<JoinPlanCodeField />);
    const input = screen.getByLabelText("Punya kode undangan?");
    expect(input).toHaveAttribute("placeholder", "Contoh: K7MPQ2");
    expect(screen.getByRole("button", { name: "Buka" })).toBeDisabled();
    await user.type(input, "k7mpq2");
    expect(input).toHaveValue("K7MPQ2");
    await user.click(screen.getByRole("button", { name: "Buka" }));
    expect(push).toHaveBeenCalledWith("/gabung/K7MPQ2");
  });

  it("MORE_NAV contains Join Plan /join-plan", () => {
    expect(MORE_NAV).toContainEqual(expect.objectContaining({ href: "/join-plan", label: "Join Plan" }));
  });
});

describe("Join Plan detail", () => {
  it("shows 70% and 'Tercapai' only when tercapai", async () => {
    seedJoinPlan();
    const { unmount } = renderWithClient(<JoinPlanDetailView id="jp-1" />);
    expect(await screen.findByText("70%")).toBeInTheDocument();
    expect(screen.getByText("Terkumpul")).toBeInTheDocument();
    expect(screen.getByText("Saldo kamu")).toBeInTheDocument();
    expect(screen.queryByText("Tercapai")).not.toBeInTheDocument();
    unmount();

    resetJoinPlanMock();
    seedJoinPlan({ total: 5_500_000, persen: 110, tercapai: true });
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    expect(await screen.findByText("110%")).toBeInTheDocument();
    expect(screen.getByText("Tercapai")).toBeInTheDocument();
  });

  it("shows a not-found panel for an unknown plan", async () => {
    renderWithClient(<JoinPlanDetailView id="nope" />);
    expect(await screen.findByText("Join Plan tidak ditemukan")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ke Join Plan" })).toHaveAttribute("href", "/join-plan");
  });

  it("setor posts idempotencyKey; retry after 500 reuses the same key; next submit uses a new key", async () => {
    seedJoinPlan();
    const user = userEvent.setup();
    const bodies = captureBodies("/api/join-plans/jp-1/entries");
    let fail = true;
    server.use(
      http.post("*/api/join-plans/:id/entries", () => {
        if (fail) {
          fail = false;
          return problem(500, "INTERNAL", "Terjadi kesalahan pada server. Coba lagi.");
        }
        return HttpResponse.json(makeJoinPlanEntry({ id: "je-new", tipe: "setor", nominal: 250_000 }), { status: 201 });
      }),
    );
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Setor / Tarik" }));
    let form = await screen.findByRole("form", { name: "Setor / Tarik" });
    await user.type(within(form).getByLabelText("Nominal"), "250000");
    await user.type(within(form).getByLabelText("Keterangan (opsional)"), "Gaji");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    expect(await within(form).findByText("Terjadi kesalahan pada server. Coba lagi.")).toBeInTheDocument();
    expect(within(form).getByLabelText("Nominal")).toHaveValue("250.000");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(screen.queryByRole("form", { name: "Setor / Tarik" })).not.toBeInTheDocument());
    expect(bodies).toHaveLength(2);
    expect(bodies[0]).toMatchObject({ tipe: "setor", nominal: 250_000, keterangan: "Gaji" });
    expect(bodies[0].idempotencyKey).toMatch(/^[0-9a-f-]{36}$/);
    expect(bodies[1].idempotencyKey).toBe(bodies[0].idempotencyKey);

    await user.click(await screen.findByRole("button", { name: "Setor / Tarik" }));
    form = await screen.findByRole("form", { name: "Setor / Tarik" });
    await user.type(within(form).getByLabelText("Nominal"), "100000");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(bodies).toHaveLength(3));
    expect(bodies[2].idempotencyKey).not.toBe(bodies[0].idempotencyKey);
  });

  it("tarik 422 shows the API detail and keeps the form", async () => {
    seedJoinPlan();
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Setor / Tarik" }));
    const form = await screen.findByRole("form", { name: "Setor / Tarik" });
    await user.click(within(form).getByRole("radio", { name: "Tarik" }));
    await user.type(within(form).getByLabelText("Nominal"), "2000000");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    expect(await within(form).findByText("Saldo kamu di Join Plan ini tidak cukup. Maksimal penarikan Rp1.500.000.")).toBeInTheDocument();
    expect(within(form).getByLabelText("Nominal")).toHaveValue("2.000.000");
  });

  it("entry error sits right above the buttons, after the inputs (visible after Simpan)", async () => {
    seedJoinPlan();
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Setor / Tarik" }));
    const form = await screen.findByRole("form", { name: "Setor / Tarik" });
    await user.click(within(form).getByRole("radio", { name: "Tarik" }));
    await user.type(within(form).getByLabelText("Nominal"), "2000000");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    const alert = await within(form).findByRole("alert");
    const follows = (a: Node, b: Node) => (a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0;
    expect(follows(within(form).getByLabelText("Keterangan (opsional)"), alert)).toBe(true);
    expect(follows(alert, within(form).getByRole("button", { name: "Simpan" }))).toBe(true);
  });

  it("other member's entry has no delete button; system entry shows 'Sistem' badge and no delete", async () => {
    seedJoinPlan({
      riwayat: [
        makeJoinPlanEntry({ id: "sys", tipe: "tarik", nominal: 300_000, sistem: true, bisaDihapus: false, keterangan: "Dikembalikan saat keluar" }),
        makeJoinPlanEntry({ id: "bud", memberId: JP_BUDI_MEMBER, nama: "Budi", milikSaya: false, bisaDihapus: false, keterangan: null, nominal: 2_000_000 }),
        makeJoinPlanEntry({ id: "mine", nominal: 1_500_000 }),
      ],
    });
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    const items = within(await screen.findByRole("heading", { name: "Riwayat setoran" }).then((h) => h.closest("section") as HTMLElement)).getAllByRole("listitem");
    expect(items).toHaveLength(3);
    expect(items[0]).toHaveTextContent("Sistem");
    expect(within(items[0]).queryByRole("button")).not.toBeInTheDocument();
    expect(within(items[1]).queryByRole("button")).not.toBeInTheDocument();
    expect(within(items[2]).getByRole("button", { name: /Hapus catatan/ })).toBeInTheDocument();
  });

  it("deleting an own entry asks inline confirmation and shows API errors", async () => {
    seedJoinPlan();
    server.use(http.delete("*/api/join-plans/:id/entries/:entryId", () => problem(409, "JOIN_PLAN_BALANCE_NEGATIVE", "Tidak bisa dihapus: saldo kamu di Join Plan ini akan minus.")));
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: /Hapus catatan/ }));
    const group = screen.getByRole("group", { name: "Hapus catatan" });
    expect(within(group).getByText("Hapus catatan ini?")).toBeInTheDocument();
    await user.click(within(group).getByRole("button", { name: "Hapus" }));
    expect(await within(group).findByText("Tidak bisa dihapus: saldo kamu di Join Plan ini akan minus.")).toBeInTheDocument();
    await user.click(within(group).getByRole("button", { name: "Batal" }));
    expect(screen.queryByRole("group", { name: "Hapus catatan" })).not.toBeInTheDocument();
  });

  it("owner sees invite panel; Salin link writes origin + /gabung/K7MPQ2; WhatsApp href starts with https://wa.me/?text=", async () => {
    seedJoinPlan();
    joinPlanMock.invite = { kode: "K7MPQ2", path: "/gabung/K7MPQ2", kedaluwarsa: "2026-12-10T10:00:00+07:00", dibuat: "2026-12-03T10:00:00+07:00" };
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    expect(await screen.findByRole("heading", { name: "Undang anggota" })).toBeInTheDocument();
    expect(await screen.findByText("K7MPQ2")).toBeInTheDocument();
    expect(screen.getByText("Berlaku sampai 10 Des 2026, 10:00")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Salin link" }));
    expect(await navigator.clipboard.readText()).toBe(`${window.location.origin}/gabung/K7MPQ2`);
    const wa = screen.getByRole("link", { name: "Bagikan ke WhatsApp" });
    expect(wa.getAttribute("href")).toMatch(/^https:\/\/wa\.me\/\?text=/);
    expect(decodeURIComponent(wa.getAttribute("href") ?? "")).toContain(`Yuk gabung Join Plan "Liburan Bali": ${window.location.origin}/gabung/K7MPQ2`);
    expect(wa).toHaveAttribute("rel", "noopener noreferrer");
    expect(wa).toHaveAttribute("target", "_blank");
  });

  it("owner without an active code can create one", async () => {
    seedJoinPlan();
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    expect(await screen.findByText("Belum ada kode undangan aktif.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Buat kode undangan" }));
    expect(await screen.findByText("K7MPQ2")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Nonaktifkan" }));
    expect(await screen.findByText("Belum ada kode undangan aktif.")).toBeInTheDocument();
  });

  it("owner adds an email (normalised, Menunggu), sees 400 error keeping input, removes the row", async () => {
    seedJoinPlan();
    joinPlanMock.emails.push({ id: "em-0", email: "citra@example.com", status: "bergabung", ditambahkan: "2026-12-03T10:00:00+07:00" });
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    expect(await screen.findByText("Hanya akun dengan email di daftar ini yang bisa gabung.")).toBeInTheDocument();
    expect(await screen.findByText("citra@example.com")).toBeInTheDocument();
    expect(screen.getByText("Sudah gabung")).toBeInTheDocument();
    const input = screen.getByLabelText("Tambah email");
    await user.type(input, "bad");
    await user.click(screen.getByRole("button", { name: "Tambah email" }));
    expect(await screen.findByText("Email tidak valid.")).toBeInTheDocument();
    expect(input).toHaveValue("bad");
    await user.clear(input);
    await user.type(input, " Budi@Example.com ");
    await user.click(screen.getByRole("button", { name: "Tambah email" }));
    expect(await screen.findByText("budi@example.com")).toBeInTheDocument();
    expect(screen.getByText("Menunggu")).toBeInTheDocument();
    expect(input).toHaveValue("");
    await user.click(screen.getByRole("button", { name: "Hapus budi@example.com" }));
    await waitFor(() => expect(screen.queryByText("budi@example.com")).not.toBeInTheDocument());
    expect(screen.getByText("citra@example.com")).toBeInTheDocument();
  });

  it("owner sees a 409 full-list message above the button", async () => {
    seedJoinPlan();
    server.use(http.post("*/api/join-plans/:id/emails", () => problem(409, "JOIN_PLAN_EMAILS_FULL", "Maksimal 50 email undangan.")));
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.type(await screen.findByLabelText("Tambah email"), "x@example.com");
    await user.click(screen.getByRole("button", { name: "Tambah email" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Maksimal 50 email undangan.");
  });

  it("member sees no invite panel, no Keluarkan, sees 'Keluar dari Join Plan'", async () => {
    asMember();
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    expect(await screen.findByRole("heading", { name: "Anggota" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Undang anggota" })).not.toBeInTheDocument();
    expect(screen.queryByText("Email yang diundang")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Keluarkan/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ubah" })).not.toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Keluar dari Join Plan" }));
    expect(screen.getByText("Keluar dari Join Plan ini? Saldo kamu Rp2.000.000 dikembalikan ke saldo utama.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Keluar" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/join-plan"));
  });

  it("remove member confirm then shows regenerate hint", async () => {
    seedJoinPlan();
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Keluarkan Budi" }));
    const group = screen.getByRole("group", { name: "Keluarkan Budi" });
    expect(within(group).getByText("Keluarkan Budi? Saldo Rp2.000.000 dikembalikan ke saldo utamanya.")).toBeInTheDocument();
    await user.click(within(group).getByRole("button", { name: "Keluarkan" }));
    expect(await screen.findByText("Buat kode undangan baru agar Budi tidak bisa bergabung lagi dengan kode lama.")).toBeInTheDocument();
    expect(await screen.findByText("Keluar", { selector: "span" })).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Buat kode baru" }));
    await waitFor(() => expect(screen.queryByText(/Buat kode undangan baru agar/)).not.toBeInTheDocument());
    expect(joinPlanMock.invite?.kode).toBe("K7MPQ2");
  });

  it("owner can edit inline and delete the plan after confirmation", async () => {
    seedJoinPlan();
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Ubah" }));
    const form = await screen.findByRole("form", { name: "Ubah Join Plan" });
    const nama = within(form).getByLabelText("Nama tujuan");
    expect(nama).toHaveValue("Liburan Bali");
    await user.clear(nama);
    await user.type(nama, "Liburan Lombok");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    expect(await screen.findByRole("heading", { level: 1, name: "Liburan Lombok" })).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Hapus Join Plan" }));
    expect(screen.getByText("Hapus Join Plan ini? Saldo setiap anggota dikembalikan ke saldo utama masing-masing.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Hapus" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/join-plan"));
  });
  it("editing only the name keeps a past targetTanggal and saves", async () => {
    seedJoinPlan({ targetTanggal: "2020-01-31" });
    const user = userEvent.setup();
    let put: Record<string, unknown> | undefined;
    server.events.removeAllListeners();
    server.events.on("request:start", async ({ request }) => {
      if (request.method === "PUT") put = (await request.clone().json()) as Record<string, unknown>;
    });
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Ubah" }));
    const form = await screen.findByRole("form", { name: "Ubah Join Plan" });
    const nama = within(form).getByLabelText("Nama tujuan");
    await user.clear(nama);
    await user.type(nama, "Liburan Lombok");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    expect(await screen.findByRole("heading", { level: 1, name: "Liburan Lombok" })).toBeInTheDocument();
    expect(put).toMatchObject({ nama: "Liburan Lombok", targetTanggal: "2020-01-31" });
    expect(screen.queryByRole("form", { name: "Ubah Join Plan" })).not.toBeInTheDocument();
  });

  it("clear-date button is labelled 'Hapus tanggal target'", async () => {
    seedJoinPlan({ targetTanggal: "2030-01-31" });
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Ubah" }));
    await user.click(await screen.findByRole("button", { name: "Hapus tanggal target" }));
    expect(screen.queryByRole("button", { name: "Hapus tanggal target" })).not.toBeInTheDocument();
  });

  it("progressbar exposes the uncapped percentage as aria-valuetext", async () => {
    seedJoinPlan({ total: 6_000_000, persen: 120, tercapai: true });
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    const bar = await screen.findByRole("progressbar");
    expect(bar).toHaveAttribute("aria-valuenow", "100");
    expect(bar).toHaveAttribute("aria-valuetext", "120%");
  });

  it("deleting the plan does not refetch the deleted plan or its invite", async () => {
    seedJoinPlan();
    const user = userEvent.setup();
    const gets: string[] = [];
    server.events.removeAllListeners();
    server.events.on("request:start", ({ request }) => {
      const path = new URL(request.url).pathname;
      if (request.method === "GET" && path.startsWith("/api/join-plans/jp-1")) gets.push(path);
    });
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await screen.findByText("Belum ada kode undangan aktif.");
    const before = gets.length;
    await user.click(screen.getByRole("button", { name: "Hapus Join Plan" }));
    await user.click(screen.getByRole("button", { name: "Hapus" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/join-plan"));
    await new Promise((r) => setTimeout(r, 100));
    expect(gets).toHaveLength(before);
  });

  it("leaving the plan does not refetch the left plan", async () => {
    asMember();
    const user = userEvent.setup();
    const gets: string[] = [];
    server.events.removeAllListeners();
    server.events.on("request:start", ({ request }) => {
      const path = new URL(request.url).pathname;
      if (request.method === "GET" && path.startsWith("/api/join-plans/jp-1")) gets.push(path);
    });
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Keluar dari Join Plan" }));
    const before = gets.length;
    await user.click(screen.getByRole("button", { name: "Keluar" }));
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/join-plan"));
    await new Promise((r) => setTimeout(r, 100));
    expect(gets).toHaveLength(before);
  });

  it("replayed idempotent entry of another type shows a notice instead of a success toast", async () => {
    seedJoinPlan();
    server.use(http.post("*/api/join-plans/:id/entries", () => HttpResponse.json(makeJoinPlanEntry({ tipe: "setor", nominal: 1_500_000 }), { status: 200 })));
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Setor / Tarik" }));
    const form = await screen.findByRole("form", { name: "Setor / Tarik" });
    await user.click(within(form).getByRole("radio", { name: "Tarik" }));
    await user.type(within(form).getByLabelText("Nominal"), "250000");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    expect(await within(form).findByText(/Catatan sebelumnya sudah tersimpan: Setor Rp1\.500\.000/)).toBeInTheDocument();
    expect(toastSuccess).not.toHaveBeenCalled();
    expect(screen.getByRole("form", { name: "Setor / Tarik" })).toBeInTheDocument();
  });

  it("matching entry shows the success toast and closes the form", async () => {
    seedJoinPlan();
    const user = userEvent.setup();
    renderWithClient(<JoinPlanDetailView id="jp-1" />);
    await user.click(await screen.findByRole("button", { name: "Setor / Tarik" }));
    const form = await screen.findByRole("form", { name: "Setor / Tarik" });
    await user.type(within(form).getByLabelText("Nominal"), "250000");
    await user.click(within(form).getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(screen.queryByRole("form", { name: "Setor / Tarik" })).not.toBeInTheDocument());
    expect(toastSuccess).toHaveBeenCalledWith("Setoran dicatat");
  });

  it("create form shows a 400 namaTampilan error even while /me has not loaded", async () => {
    server.use(
      http.get("*/api/auth/me", () => new Promise(() => {})),
      http.post("*/api/join-plans", () => problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: { namaTampilan: ["Nama tampilan wajib diisi."] } })),
    );
    const user = userEvent.setup();
    renderWithClient(<JoinPlanListView />);
    await user.click(await screen.findByRole("button", { name: "Buat Join Plan" }));
    const form = await screen.findByRole("form", { name: "Buat Join Plan" });
    await user.type(within(form).getByLabelText("Nama tujuan"), "Dana darurat");
    await user.type(within(form).getByLabelText("Target"), "1000000");
    await user.click(within(form).getByRole("button", { name: "Buat" }));
    expect(await within(form).findByText("Nama tampilan wajib diisi.")).toBeInTheDocument();
    expect(within(form).getByLabelText("Nama tampilan")).toBeInTheDocument();
  });
});
