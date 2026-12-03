import { http, HttpResponse } from "msw";
import type { JoinPlanDetail, JoinPlanEmail, JoinPlanEntry, JoinPlanInput, JoinPlanInvite, JoinPlanRiwayat } from "@/lib/api/join-plans";
import { formatRupiah } from "@/lib/format";
import { todayJakarta } from "@/lib/month";
import { joinPlanInvite, makeJoinPlanDetail, makeJoinPlanMember, summaryOf } from "../fixtures-join-plans";
import { problem } from "./problem";

type Body = Partial<JoinPlanInput> & { namaTampilan?: string | null };

function fresh() {
  return { plans: [] as JoinPlanDetail[], riwayat: [] as JoinPlanRiwayat[], invite: null as JoinPlanInvite | null, emails: [] as JoinPlanEmail[] };
}

export const joinPlanMock = fresh();

export function resetJoinPlanMock() {
  Object.assign(joinPlanMock, fresh());
}

export function seedJoinPlan(over: Partial<JoinPlanDetail> = {}) {
  const plan = makeJoinPlanDetail(over);
  joinPlanMock.plans.push(plan);
  return plan;
}

const find = (id: unknown) => joinPlanMock.plans.find((p) => p.id === String(id));
const notFound = () => problem(404, "NOT_FOUND", "Data tidak ditemukan.");
const forbidden = () => problem(403, "JOIN_PLAN_FORBIDDEN", "Hanya pemilik Join Plan yang bisa melakukan ini.");
const invalidCode = () => problem(404, "JOIN_PLAN_INVITE_INVALID", "Kode undangan tidak valid, sudah tidak berlaku, atau email akunmu belum diundang.");
const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

function validate(b: Body, stored?: string | null) {
  const fields: Record<string, string[]> = {};
  const nama = (b.nama ?? "").trim();
  if (!nama) fields.nama = ["Nama wajib diisi."];
  else if (nama.length > 60) fields.nama = ["Nama maksimal 60 karakter."];
  if (!Number.isInteger(b.target) || (b.target as number) < 1) fields.target = ["Target harus antara 1 dan 1.000.000.000.000."];
  if (b.targetTanggal && b.targetTanggal !== stored && b.targetTanggal < todayJakarta()) fields.targetTanggal = ["Tanggal target tidak boleh sebelum hari ini."];
  if (b.warna && !/^#[0-9A-Fa-f]{6}$/.test(b.warna)) fields.warna = ["Warna harus berformat #RRGGBB."];
  return fields;
}

function recompute(p: JoinPlanDetail) {
  p.total = p.anggota.reduce((n, m) => n + m.saldo, 0);
  p.persen = p.total > 0 ? Math.floor((p.total * 100) / p.target) : 0;
  p.tercapai = p.total >= p.target;
  p.saldoSaya = p.anggota.find((m) => m.id === p.memberIdSaya)?.saldo ?? 0;
  p.jumlahAnggota = p.anggota.filter((m) => m.status === "aktif").length;
}

function ownerOnly(p: JoinPlanDetail | undefined) {
  if (!p) return notFound();
  return p.peranSaya === "pemilik" ? undefined : forbidden();
}

export const joinPlanHandlers = [
  http.get("*/api/join-plans", () => HttpResponse.json({ aktif: joinPlanMock.plans.map(summaryOf), riwayat: joinPlanMock.riwayat, maksAnggota: 20 })),
  http.post("*/api/join-plans", async ({ request }) => {
    const b = (await request.json()) as Body;
    const fields = validate(b);
    if (Object.keys(fields).length > 0) return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: fields });
    const plan = makeJoinPlanDetail({
      id: `jp-${joinPlanMock.plans.length + 1}`,
      nama: (b.nama ?? "").trim(),
      emoji: b.emoji || null,
      warna: b.warna || null,
      target: b.target as number,
      targetTanggal: b.targetTanggal ?? null,
      anggota: [makeJoinPlanMember({ saldo: 0, totalSetor: 0 })],
      riwayat: [],
    });
    recompute(plan);
    joinPlanMock.plans.push(plan);
    return HttpResponse.json(plan, { status: 201, headers: { Location: `/api/join-plans/${plan.id}` } });
  }),
  http.get("*/api/join-plans/:id", ({ params }) => {
    const p = find(params.id);
    return p ? HttpResponse.json(p) : notFound();
  }),
  http.put("*/api/join-plans/:id", async ({ params, request }) => {
    const p = find(params.id);
    const denied = ownerOnly(p);
    if (denied || !p) return denied ?? notFound();
    const b = (await request.json()) as Body;
    const fields = validate(b, p.targetTanggal);
    if (Object.keys(fields).length > 0) return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: fields });
    Object.assign(p, { nama: (b.nama ?? "").trim(), target: b.target, targetTanggal: b.targetTanggal ?? null, emoji: b.emoji || null, warna: b.warna || null });
    recompute(p);
    return HttpResponse.json(p);
  }),
  http.delete("*/api/join-plans/:id", ({ params }) => {
    const p = find(params.id);
    const denied = ownerOnly(p);
    if (denied || !p) return denied ?? notFound();
    joinPlanMock.plans = joinPlanMock.plans.filter((x) => x !== p);
    return new HttpResponse(null, { status: 204 });
  }),
  http.post("*/api/join-plans/:id/entries", async ({ params, request }) => {
    const p = find(params.id);
    const me = p?.anggota.find((m) => m.id === p.memberIdSaya);
    if (!p || !me) return notFound();
    const b = (await request.json()) as { tipe: "setor" | "tarik"; nominal: number; keterangan?: string | null };
    if (!Number.isInteger(b.nominal) || b.nominal < 1) {
      return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: { nominal: ["Nominal harus antara 1 dan 1.000.000.000.000."] } });
    }
    if (b.tipe === "tarik" && b.nominal > me.saldo) {
      return problem(422, "JOIN_PLAN_INSUFFICIENT", `Saldo kamu di Join Plan ini tidak cukup. Maksimal penarikan ${formatRupiah(me.saldo)}.`, { saldoTersedia: me.saldo });
    }
    const entry: JoinPlanEntry = {
      id: `je-${p.riwayat.length + 10}`,
      memberId: me.id,
      nama: me.nama,
      tipe: b.tipe,
      nominal: b.nominal,
      tanggal: todayJakarta(),
      keterangan: b.keterangan ?? null,
      sistem: false,
      milikSaya: true,
      bisaDihapus: true,
      createdAt: new Date().toISOString(),
    };
    p.riwayat.unshift(entry);
    me.saldo += b.tipe === "setor" ? b.nominal : -b.nominal;
    if (b.tipe === "setor") me.totalSetor += b.nominal;
    else me.totalTarik += b.nominal;
    recompute(p);
    return HttpResponse.json(entry, { status: 201 });
  }),
  http.delete("*/api/join-plans/:id/entries/:entryId", ({ params }) => {
    const p = find(params.id);
    const e = p?.riwayat.find((x) => x.id === params.entryId && x.milikSaya);
    const me = p?.anggota.find((m) => m.id === p.memberIdSaya);
    if (!p || !e || !me) return notFound();
    if (e.sistem) return problem(409, "JOIN_PLAN_ENTRY_SYSTEM", "Catatan sistem tidak bisa dihapus.");
    const delta = e.tipe === "setor" ? -e.nominal : e.nominal;
    if (me.saldo + delta < 0) return problem(409, "JOIN_PLAN_BALANCE_NEGATIVE", "Tidak bisa dihapus: saldo kamu di Join Plan ini akan minus.");
    me.saldo += delta;
    p.riwayat = p.riwayat.filter((x) => x !== e);
    recompute(p);
    return new HttpResponse(null, { status: 204 });
  }),
  http.post("*/api/join-plans/:id/keluar", ({ params }) => {
    const p = find(params.id);
    if (!p) return notFound();
    if (p.peranSaya === "pemilik") return problem(409, "JOIN_PLAN_OWNER_CANNOT_LEAVE", "Pemilik tidak bisa keluar. Hapus Join Plan jika sudah tidak dipakai.");
    const dikembalikan = p.saldoSaya;
    joinPlanMock.plans = joinPlanMock.plans.filter((x) => x !== p);
    return HttpResponse.json({ dikembalikan });
  }),
  http.delete("*/api/join-plans/:id/members/:memberId", ({ params }) => {
    const p = find(params.id);
    const denied = ownerOnly(p);
    if (denied || !p) return denied ?? notFound();
    const m = p.anggota.find((x) => x.id === params.memberId && x.status === "aktif");
    if (!m) return notFound();
    if (m.saya) return problem(409, "JOIN_PLAN_OWNER_CANNOT_LEAVE", "Pemilik tidak bisa keluar. Hapus Join Plan jika sudah tidak dipakai.");
    const dikembalikan = m.saldo;
    m.saldo = 0;
    m.status = "dikeluarkan";
    recompute(p);
    return HttpResponse.json({ dikembalikan });
  }),
  http.get("*/api/join-plans/:id/invite", ({ params }) => ownerOnly(find(params.id)) ?? HttpResponse.json({ undangan: joinPlanMock.invite })),
  http.post("*/api/join-plans/:id/invite", ({ params }) => {
    const denied = ownerOnly(find(params.id));
    if (denied) return denied;
    joinPlanMock.invite = { ...joinPlanInvite };
    return HttpResponse.json({ undangan: joinPlanMock.invite }, { status: 201 });
  }),
  http.delete("*/api/join-plans/:id/invite", ({ params }) => {
    const denied = ownerOnly(find(params.id));
    if (denied) return denied;
    joinPlanMock.invite = null;
    return new HttpResponse(null, { status: 204 });
  }),
  http.get("*/api/join-plans/:id/emails", ({ params }) => ownerOnly(find(params.id)) ?? HttpResponse.json({ emails: joinPlanMock.emails, maks: 50 })),
  http.post("*/api/join-plans/:id/emails", async ({ params, request }) => {
    const denied = ownerOnly(find(params.id));
    if (denied) return denied;
    const email = (((await request.json()) as { email?: string }).email ?? "").trim().toLowerCase();
    if (!email || email.length > 254 || !EMAIL_RE.test(email)) return problem(400, "VALIDATION_FAILED", "Periksa kembali isian Anda.", { errors: { email: ["Email tidak valid."] } });
    const existing = joinPlanMock.emails.find((e) => e.email === email);
    if (existing) return HttpResponse.json(existing);
    if (joinPlanMock.emails.length >= 50) return problem(409, "JOIN_PLAN_EMAILS_FULL", "Maksimal 50 email undangan.");
    const item: JoinPlanEmail = { id: `je-mail-${joinPlanMock.emails.length + 1}`, email, status: "menunggu", ditambahkan: new Date().toISOString() };
    joinPlanMock.emails.push(item);
    return HttpResponse.json(item, { status: 201 });
  }),
  http.delete("*/api/join-plans/:id/emails/:emailId", ({ params }) => {
    const denied = ownerOnly(find(params.id));
    if (denied) return denied;
    if (!joinPlanMock.emails.some((e) => e.id === params.emailId)) return notFound();
    joinPlanMock.emails = joinPlanMock.emails.filter((e) => e.id !== params.emailId);
    return new HttpResponse(null, { status: 204 });
  }),
  http.get("*/api/gabung/:kode", ({ params }) =>
    String(params.kode).toUpperCase() === joinPlanInvite.kode
      ? HttpResponse.json({ nama: "Liburan Bali", emoji: "🏝️", warna: "#22C55E", pengundang: "Ani", sudahBergabung: false, joinPlanId: null })
      : invalidCode(),
  ),
  http.post("*/api/gabung/:kode", ({ params }) =>
    String(params.kode).toUpperCase() === joinPlanInvite.kode ? HttpResponse.json({ joinPlanId: "jp-1" }, { status: 201 }) : invalidCode(),
  ),
];
