import type { LivingCost } from "@/lib/api/living-cost";

export function makeLivingCost(): LivingCost {
  return {
    dailyPlatformId: "6f1c0000-0000-4000-8000-000000000001",
    pacing: {
      bulan: "2026-12",
      periodeMulai: "2026-11-25",
      periodeSelesai: "2026-12-24",
      hariPeriode: 30,
      hariBerjalan: 9,
      hariTersisa: 22,
      rencana: 3000000,
      terpakai: 1200000,
      seharusnya: 900000,
      selisih: -300000,
      jatahPerHari: 100000,
      jatahPerMinggu: 700000,
      sisaJatah: 1800000,
      sisaJatahPerHariRencana: 81818,
      sisaJatahPerHari: 45454,
      saldoSekarang: 5000000,
      tagihanBelumDibayar: 4000000,
      setoranBelum: 0,
      saldoTersedia: 1000000,
      dibatasiSaldo: true,
      proyeksiAkhirPeriode: -800000,
    },
    estimasi: {
      rataRata: 2866667,
      jumlahBulan: 3,
      tren: "naik",
      rencanaBulanIni: 3000000,
      selisihVsRencana: 133333,
      bulan: [
        { bulan: "2026-09", periodeMulai: "2026-08-25", periodeSelesai: "2026-09-24", realisasi: 2600000, rencana: 3000000 },
        { bulan: "2026-10", periodeMulai: "2026-09-25", periodeSelesai: "2026-10-24", realisasi: 3100000, rencana: 3000000 },
        { bulan: "2026-11", periodeMulai: "2026-10-25", periodeSelesai: "2026-11-24", realisasi: 2900000, rencana: 3000000 },
      ],
    },
    peringatan: [{ bulan: "2027-01", masuk: 10000000, keluarNonHidup: 4500000, setoranTabungan: 3000000, sisaUntukHidup: 2500000, estimasi: 2866667, kurang: 366667 }],
  };
}

export function makeLivingCostUnset(): LivingCost {
  return { dailyPlatformId: null, pacing: null, estimasi: null, peringatan: [] };
}
