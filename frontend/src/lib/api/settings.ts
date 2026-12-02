import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { DateStr, Month } from "./types";

export type Settings = {
  saldoAwal: number;
  tanggalSaldoAwal: DateStr;
  bulanMulaiRencana: Month;
  gajiDefault: number;
  tanggalBatasGaji: number;
  targetTabunganPerBulan: number;
  bufferMinimum: number;
  saldoAwalTabungan: number;
  timezone: string;
  mataUang: string;
};

export type SettingsInput = Omit<Settings, "timezone" | "mataUang">;

export function useSettings() {
  return useQuery({ queryKey: queryKeys.settings, queryFn: () => apiFetch<Settings>("/api/settings"), staleTime: 10 * 60_000 });
}

export function useSaveSettings() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: SettingsInput) => apiFetch<Settings>("/api/settings", { method: "PUT", json: body }),
    onSuccess: (data) => {
      qc.setQueryData(queryKeys.settings, data);
      return invalidateMoney(qc);
    },
  });
}

export function useChangePassword() {
  return useMutation({
    mutationFn: (body: { currentPassword: string; newPassword: string }) => apiFetch<void>("/api/auth/change-password", { method: "POST", json: body }),
  });
}
