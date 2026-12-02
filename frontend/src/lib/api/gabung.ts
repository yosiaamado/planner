import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";

export type GabungPreview = {
  nama: string;
  emoji: string | null;
  warna: string | null;
  pengundang: string;
  sudahBergabung: boolean;
  joinPlanId: string | null;
};

const normalise = (kode: string) => kode.trim().toUpperCase();

export function useGabungPreview(kode: string) {
  const code = normalise(kode);
  return useQuery({
    queryKey: ["gabung", code],
    queryFn: () => apiFetch<GabungPreview>(`/api/gabung/${encodeURIComponent(code)}`),
    retry: false,
    // Each preview spends the server's per-user code-attempt budget, so never refetch implicitly.
    staleTime: 5 * 60_000,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  });
}

export function useJoinByCode(kode: string) {
  const qc = useQueryClient();
  const code = normalise(kode);
  return useMutation({
    mutationFn: (body: { namaTampilan?: string | null }) =>
      apiFetch<{ joinPlanId: string }>(`/api/gabung/${encodeURIComponent(code)}`, { method: "POST", json: body }),
    onSuccess: (res) => {
      // Patch instead of invalidate: a refetch would spend another try of the server's per-user code limit.
      qc.setQueryData<GabungPreview>(["gabung", code], (p) => p && { ...p, sudahBergabung: true, joinPlanId: res.joinPlanId });
      return Promise.all([qc.invalidateQueries({ queryKey: ["join-plans"] }), qc.invalidateQueries({ queryKey: queryKeys.me })]);
    },
  });
}
