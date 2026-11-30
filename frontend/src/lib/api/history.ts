import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";
import type { Month } from "./types";

export type HistoryMonth = {
  bulan: Month;
  status: string;
  pendapatanBersih: number | null;
  pendapatanRumus: string | null;
  needs: number | null;
  totalCicilan: number;
  items: { platformId: string; platformName: string; nominal: number }[];
};

export function useHistory() {
  return useQuery({
    queryKey: queryKeys.history,
    queryFn: () => apiFetch<{ months: HistoryMonth[] }>("/api/history"),
    staleTime: 10 * 60_000,
  });
}
