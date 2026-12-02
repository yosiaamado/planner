import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";
import type { DateStr, Month } from "./types";

export type LivingTren = "naik" | "turun" | "stabil";

export type LivingPacing = {
  bulan: Month;
  periodeMulai: DateStr;
  periodeSelesai: DateStr;
  hariPeriode: number;
  hariBerjalan: number;
  hariTersisa: number;
  rencana: number;
  terpakai: number;
  seharusnya: number;
  selisih: number;
  jatahPerHari: number;
  jatahPerMinggu: number;
  sisaJatah: number;
  sisaJatahPerHariRencana: number;
  sisaJatahPerHari: number;
  saldoSekarang: number;
  tagihanBelumDibayar: number;
  setoranBelum: number;
  saldoTersedia: number;
  dibatasiSaldo: boolean;
  proyeksiAkhirPeriode: number;
};

export type LivingEstimasiBulan = { bulan: Month; periodeMulai: DateStr; periodeSelesai: DateStr; realisasi: number; rencana: number };

export type LivingEstimasi = {
  rataRata: number;
  jumlahBulan: number;
  tren: LivingTren;
  rencanaBulanIni: number;
  selisihVsRencana: number;
  bulan: LivingEstimasiBulan[];
};

export type LivingPeringatan = {
  bulan: Month;
  masuk: number;
  keluarNonHidup: number;
  setoranTabungan: number;
  sisaUntukHidup: number;
  estimasi: number;
  kurang: number;
};

export type LivingCost = {
  dailyPlatformId: string | null;
  pacing: LivingPacing | null;
  estimasi: LivingEstimasi | null;
  peringatan: LivingPeringatan[];
};

export function useLivingCost(from?: Month, to?: Month, enabled = true) {
  const qs = new URLSearchParams();
  if (from) qs.set("from", from);
  if (to) qs.set("to", to);
  const query = qs.toString();
  const suffix = query ? `?${query}` : "";
  return useQuery({
    enabled,
    queryKey: queryKeys.livingCost(from, to),
    queryFn: () => apiFetch<LivingCost>(`/api/living-cost${suffix}`),
  });
}
