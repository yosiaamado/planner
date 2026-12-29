import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";
import type { BillItem } from "./bills";
import type { DateStr, Jenis, Month, RencanaStatus } from "./types";

export type StatusRencanaLevel = "sangat_on_track" | "on_track" | "waspada" | "melenceng" | "keluar_jalur";

export type DashboardStatusRencana = {
  level: StatusRencanaLevel;
  levelDasar: StatusRencanaLevel;
  persen: number;
  selisih: number;
  asetProyeksi: number;
  asetRencana: number;
  saldoProyeksi: number;
  keluarRencana: number;
  terlambat: { platformId: string; name: string; jenis: Jenis; jatuhTempo: DateStr; rencana: number; realisasi: number; sisa: number; status: RencanaStatus }[];
  totalTerlambat: number;
};

export type DashboardTabungan = { saldoUtama: number; saldoTabungan: number; saldoJoinPlan: number; totalAset: number; rencanaBulanIni: number; setorBulanIni: number };

export type Dashboard = {
  today: DateStr;
  currentMonth: Month;
  saldoSekarang: number;
  bulanIni: {
    rencana: { masuk: number; keluar: number; sisa: number };
    realisasi: { masuk: number; keluar: number; sisa: number };
  };
  tagihan: { total: number; lunas: number };
  peringatan: { level: "minus" | "buffer"; bulan: Month; saldo: number }[];
  tagihanBelumLunas: BillItem[];
  /** Bills of the previous budget month that are still open. */
  tunggakan: BillItem[];
  proyeksi: { bulan: Month; saldo: number }[];
  bufferMinimum: number;
  bebasUtang: { bulanTerakhir: Month | null; sisaCicilanBulanIni: number; sisaCicilanSetelahBulanIni: number };
  tabunganAman: { bulanIni: number; akhirProyeksi: number };
  tanggalBatasGaji: number;
  penyesuaianTerakhir: DateStr | null;
  tabungan: DashboardTabungan;
  statusRencana: DashboardStatusRencana | null;
};

export function useDashboard() {
  return useQuery({ queryKey: queryKeys.dashboard, queryFn: () => apiFetch<Dashboard>("/api/dashboard") });
}
