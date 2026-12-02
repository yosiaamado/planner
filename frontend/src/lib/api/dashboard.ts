import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";
import type { BillItem } from "./bills";
import type { DateStr, Month } from "./types";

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
  proyeksi: { bulan: Month; saldo: number }[];
  bufferMinimum: number;
  bebasUtang: { bulanTerakhir: Month | null; sisaCicilanBulanIni: number; sisaCicilanSetelahBulanIni: number };
  tabunganAman: { bulanIni: number; akhirProyeksi: number };
  tanggalBatasGaji: number;
  penyesuaianTerakhir: DateStr | null;
};

export function useDashboard() {
  return useQuery({ queryKey: queryKeys.dashboard, queryFn: () => apiFetch<Dashboard>("/api/dashboard") });
}
