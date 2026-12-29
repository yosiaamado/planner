import type { BillItem } from "@/lib/api/bills";
import type { Dashboard } from "@/lib/api/dashboard";
import type { Platform } from "@/lib/api/platforms";
import type { Session } from "@/lib/api/sessions";
import type { Settings } from "@/lib/api/settings";
import type { Jenis } from "@/lib/api/types";

export const user = { id: "u-1", email: "pengguna@example.com", name: "Pengguna" };

export const settings: Settings = {
  saldoAwal: 2100000,
  tanggalSaldoAwal: "2026-11-30",
  bulanMulaiRencana: "2026-12",
  gajiDefault: 9000000,
  tanggalBatasGaji: 25,
  targetTabunganPerBulan: 3000000,
  bufferMinimum: 500000,
  saldoAwalTabungan: 0,
  timezone: "Asia/Jakarta",
  mataUang: "IDR",
};

function platform(id: string, name: string, jenis: Jenis, sortOrder: number, recentUseCount = 0): Platform {
  return { id, name, jenis, aliases: [], isActive: true, sortOrder, warna: null, catatan: null, hasData: true, recentUseCount, tanggalJatuhTempo: null };
}

export const platforms: Platform[] = [
  platform("p-gaji", "Gaji", "pemasukan", 1, 6),
  platform("p-thr", "THR", "pemasukan_tambahan", 1),
  platform("p-cair", "Cair Pinjaman 15 jt", "pemasukan_tambahan", 2),
  platform("p-kos", "Kos", "pengeluaran_rutin", 1, 3),
  platform("p-hidup", "Biaya hidup", "pengeluaran_rutin", 2, 12),
  platform("p-paylater-a", "Paylater A", "cicilan_utang", 1, 4),
  platform("p-paylater-b", "Paylater B", "cicilan_utang", 2, 2),
  platform("p-paylater-c", "Paylater C", "cicilan_utang", 3, 1),
  platform("p-pinjol-d", "Pinjol D", "cicilan_utang", 4, 1),
  platform("p-paylater-e", "Paylater E", "cicilan_utang", 5),
  platform("p-paylater-f", "Paylater F", "cicilan_utang", 6),
  platform("p-teman-in", "Pinjam ke teman", "pemasukan_tambahan", 3),
  platform("p-teman-out", "Bayar ke teman", "cicilan_utang", 9),
  platform("p-loan1", "Pinjaman 15 jt", "cicilan_utang", 7),
  { ...platform("p-lama", "Paylater Lama", "cicilan_utang", 8), isActive: false },
];

export const sessions: Session[] = [
  { id: "s-1", deviceLabel: "Chrome · Windows", userAgent: "Mozilla/5.0", ipLast: "203.0.113.5", createdAt: "2026-11-01T09:00:00+07:00", lastSeenAt: "2026-11-30T08:00:00+07:00", current: true },
  { id: "s-2", deviceLabel: "Chrome · Android", userAgent: "Mozilla/5.0", ipLast: "203.0.113.8", createdAt: "2026-10-10T09:00:00+07:00", lastSeenAt: "2026-11-29T20:00:00+07:00", current: false },
  { id: "s-3", deviceLabel: "Safari · iPhone", userAgent: "Mozilla/5.0", ipLast: "203.0.113.9", createdAt: "2026-09-10T09:00:00+07:00", lastSeenAt: "2026-11-20T12:00:00+07:00", current: false },
];

function bill(platformId: string, platformName: string, jenis: Jenis, rencana: number): BillItem {
  return { platformId, platformName, jenis, bulan: "2026-12", rencana, realisasi: 0, sisa: rencana, lebih: 0, status: "belum_bayar", manualLunas: null };
}

export function makeBills(): BillItem[] {
  return [
    bill("p-kos", "Kos", "pengeluaran_rutin", 2000000),
    bill("p-hidup", "Biaya hidup", "pengeluaran_rutin", 3000000),
    bill("p-paylater-a", "Paylater A", "cicilan_utang", 2650000),
    bill("p-paylater-b", "Paylater B", "cicilan_utang", 1730000),
    bill("p-paylater-c", "Paylater C", "cicilan_utang", 1000000),
    bill("p-pinjol-d", "Pinjol D", "cicilan_utang", 425000),
    bill("p-paylater-e", "Paylater E", "cicilan_utang", 400000),
    bill("p-paylater-f", "Paylater F", "cicilan_utang", 300000),
  ];
}

export function makeDashboard(): Dashboard {
  const bills = makeBills();
  const saldo = [8540000, -1480000, 4620000, 4930000, 8150000, 10400000, 14300000, 17500000, 20700000, 23900000, 26900000, 28500000, 31400000];
  const months = ["2026-12", "2027-01", "2027-02", "2027-03", "2027-04", "2027-05", "2027-06", "2027-07", "2027-08", "2027-09", "2027-10", "2027-11", "2027-12"];
  return {
    today: "2026-12-01",
    currentMonth: "2026-12",
    saldoSekarang: 2100000,
    bulanIni: {
      rencana: { masuk: 15000000, keluar: 8560000, sisa: 6440000 },
      realisasi: { masuk: 0, keluar: 0, sisa: 0 },
    },
    tagihan: { total: bills.length, lunas: 0 },
    peringatan: [{ level: "minus", bulan: "2027-01", saldo: -1480000 }],
    tagihanBelumLunas: bills,
    tunggakan: [],
    proyeksi: months.map((bulan, i) => ({ bulan, saldo: saldo[i] })),
    bufferMinimum: 500000,
    bebasUtang: { bulanTerakhir: "2027-12", sisaCicilanBulanIni: 5410000, sisaCicilanSetelahBulanIni: 48250000 },
    tabunganAman: { bulanIni: 0, akhirProyeksi: 31400000 },
    tanggalBatasGaji: 25,
    penyesuaianTerakhir: null,
    tabungan: { saldoUtama: 2100000, saldoTabungan: 0, saldoJoinPlan: 0, totalAset: 2100000, rencanaBulanIni: 0, setorBulanIni: 0 },
    statusRencana: {
      level: "on_track",
      levelDasar: "on_track",
      persen: 0,
      selisih: 0,
      asetProyeksi: 8540000,
      asetRencana: 8540000,
      saldoProyeksi: 8540000,
      keluarRencana: 8560000,
      terlambat: [],
      totalTerlambat: 0,
    },
  };
}
