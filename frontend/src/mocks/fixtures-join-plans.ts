import type { JoinPlanDetail, JoinPlanEntry, JoinPlanInvite, JoinPlanMember, JoinPlanRiwayat, JoinPlanSummary } from "@/lib/api/join-plans";

export const JP_ID = "jp-1";
export const JP_OWNER_MEMBER = "jm-1";
export const JP_BUDI_MEMBER = "jm-2";

export const joinPlanInvite: JoinPlanInvite = {
  kode: "K7MPQ2",
  path: "/gabung/K7MPQ2",
  kedaluwarsa: "2026-12-10T10:00:00+07:00",
  dibuat: "2026-12-03T10:00:00+07:00",
};

export function makeJoinPlanEntry(over: Partial<JoinPlanEntry> = {}): JoinPlanEntry {
  return {
    id: "je-1",
    memberId: JP_OWNER_MEMBER,
    nama: "Ani",
    tipe: "setor",
    nominal: 1_500_000,
    tanggal: "2026-12-01",
    keterangan: "Gaji Desember",
    sistem: false,
    milikSaya: true,
    bisaDihapus: true,
    createdAt: "2026-12-01T09:00:00+07:00",
    ...over,
  };
}

export function makeJoinPlanMember(over: Partial<JoinPlanMember> = {}): JoinPlanMember {
  return {
    id: JP_OWNER_MEMBER,
    nama: "Ani",
    peran: "pemilik",
    status: "aktif",
    saldo: 1_500_000,
    totalSetor: 1_500_000,
    totalTarik: 0,
    bergabung: "2026-12-01",
    saya: true,
    ...over,
  };
}

export function makeJoinPlanDetail(over: Partial<JoinPlanDetail> = {}): JoinPlanDetail {
  return {
    id: JP_ID,
    nama: "Liburan Bali",
    emoji: "🏝️",
    warna: "#22C55E",
    target: 5_000_000,
    targetTanggal: "2027-06-30",
    total: 3_500_000,
    persen: 70,
    tercapai: false,
    saldoSaya: 1_500_000,
    peranSaya: "pemilik",
    memberIdSaya: JP_OWNER_MEMBER,
    jumlahAnggota: 2,
    maksAnggota: 20,
    anggota: [
      makeJoinPlanMember(),
      makeJoinPlanMember({ id: JP_BUDI_MEMBER, nama: "Budi", peran: "anggota", saldo: 2_000_000, totalSetor: 2_000_000, bergabung: "2026-12-02", saya: false }),
    ],
    riwayat: [
      makeJoinPlanEntry({ id: "je-2", memberId: JP_BUDI_MEMBER, nama: "Budi", nominal: 2_000_000, tanggal: "2026-12-02", keterangan: null, milikSaya: false, bisaDihapus: false, createdAt: "2026-12-02T09:00:00+07:00" }),
      makeJoinPlanEntry(),
    ],
    ...over,
  };
}

export function summaryOf(d: JoinPlanDetail): JoinPlanSummary {
  return {
    id: d.id,
    nama: d.nama,
    emoji: d.emoji,
    warna: d.warna,
    target: d.target,
    targetTanggal: d.targetTanggal,
    total: d.total,
    persen: d.persen,
    tercapai: d.tercapai,
    saldoSaya: d.saldoSaya,
    peranSaya: d.peranSaya,
    jumlahAnggota: d.jumlahAnggota,
  };
}

export const joinPlanRiwayat: JoinPlanRiwayat = { nama: "Motor baru", emoji: "🏍️", status: "dikeluarkan", berakhir: "2026-12-03", totalSetor: 2_000_000, totalTarik: 2_000_000 };
