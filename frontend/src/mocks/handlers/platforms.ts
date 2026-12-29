import { http, HttpResponse } from "msw";
import type { Platform, PlatformInput } from "@/lib/api/platforms";
import { problem } from "./problem";
import { state } from "./state";

function collision(input: PlatformInput, selfId?: string) {
  const name = input.name.trim().toLowerCase();
  const others = state.platforms.filter((p) => p.id !== selfId);
  if (others.some((p) => p.name.toLowerCase() === name)) return problem(409, "PLATFORM_NAME_TAKEN", "Nama platform sudah dipakai.");
  for (const alias of input.aliases ?? []) {
    const a = alias.toLowerCase();
    if (others.some((p) => p.name.toLowerCase() === a || p.aliases.some((x) => x.toLowerCase() === a))) {
      return problem(409, "ALIAS_TAKEN", "Alias sudah dipakai platform lain.", { alias });
    }
  }
  return null;
}

export const platformsHandlers = [
  http.get("*/api/platforms", ({ request }) => {
    const includeArchived = new URL(request.url).searchParams.get("includeArchived") === "true";
    return HttpResponse.json(state.platforms.filter((p) => includeArchived || p.isActive));
  }),
  http.post("*/api/platforms", async ({ request }) => {
    const input = (await request.json()) as PlatformInput;
    const clash = collision(input);
    if (clash) return clash;
    const created: Platform = {
      id: `p-${crypto.randomUUID().slice(0, 8)}`,
      name: input.name.trim(),
      jenis: input.jenis,
      aliases: input.aliases ?? [],
      isActive: true,
      sortOrder: Math.max(0, ...state.platforms.map((p) => p.sortOrder)) + 1,
      warna: input.warna ?? null,
      catatan: input.catatan ?? null,
      tanggalJatuhTempo: input.tanggalJatuhTempo || null,
      hasData: false,
      recentUseCount: 0,
    };
    state.platforms.push(created);
    return HttpResponse.json(created, { status: 201 });
  }),
  http.put("*/api/platforms/:id", async ({ request, params }) => {
    const input = (await request.json()) as PlatformInput;
    const current = state.platforms.find((p) => p.id === params.id);
    if (!current) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
    const clash = collision(input, current.id);
    if (clash) return clash;
    if (current.hasData && current.jenis !== input.jenis && current.id === "p-cair") {
      return problem(409, "PLATFORM_JENIS_LOCKED", "Jenis dikunci karena dipakai pinjaman.");
    }
    Object.assign(current, { name: input.name.trim(), jenis: input.jenis, aliases: input.aliases ?? [], warna: input.warna ?? null, catatan: input.catatan ?? null, tanggalJatuhTempo: input.tanggalJatuhTempo === undefined ? current.tanggalJatuhTempo : input.tanggalJatuhTempo || null });
    return HttpResponse.json(current);
  }),
  http.post("*/api/platforms/:id/:action", ({ params }) => {
    const current = state.platforms.find((p) => p.id === params.id);
    if (!current) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
    current.isActive = params.action === "unarchive";
    return HttpResponse.json(current);
  }),
  http.delete("*/api/platforms/:id", ({ params }) => {
    const current = state.platforms.find((p) => p.id === params.id);
    if (!current) return problem(404, "NOT_FOUND", "Platform tidak ditemukan.");
    if (current.hasData) return problem(409, "PLATFORM_IN_USE", "Platform masih punya rencana, transaksi, atau pinjaman.");
    state.platforms = state.platforms.filter((p) => p.id !== current.id);
    return new HttpResponse(null, { status: 204 });
  }),
];
