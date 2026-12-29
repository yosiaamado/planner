import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";
import type { Jenis } from "./types";

export type Platform = {
  id: string;
  name: string;
  jenis: Jenis;
  aliases: string[];
  isActive: boolean;
  sortOrder: number;
  warna: string | null;
  catatan: string | null;
  hasData: boolean;
  recentUseCount: number;
  tanggalJatuhTempo: number | null;
};

export type PlatformInput = {
  name: string;
  jenis: Jenis;
  aliases?: string[];
  warna?: string | null;
  catatan?: string | null;
  sortOrder?: number;
  /** 1–31 sets the due day, 0 removes it, left out keeps the current one. */
  tanggalJatuhTempo?: number;
};

export function usePlatforms(includeArchived = false) {
  return useQuery({
    queryKey: queryKeys.platforms(includeArchived),
    queryFn: () => apiFetch<Platform[]>(`/api/platforms?includeArchived=${includeArchived}`),
    staleTime: 5 * 60_000,
  });
}

function useInvalidatePlatforms() {
  const qc = useQueryClient();
  return () => Promise.all(["platforms", "plans", "fixed-costs", "summary", "summary-platforms", "bills", "dashboard", "living-cost", "daily", "notifications"].map((k) => qc.invalidateQueries({ queryKey: [k] })));
}

export function useSavePlatform(editId?: string) {
  const invalidate = useInvalidatePlatforms();
  return useMutation({
    mutationFn: (body: PlatformInput) =>
      editId ? apiFetch<Platform>(`/api/platforms/${editId}`, { method: "PUT", json: body }) : apiFetch<Platform>("/api/platforms", { method: "POST", json: body }),
    onSuccess: invalidate,
  });
}

export function useArchivePlatform() {
  const invalidate = useInvalidatePlatforms();
  return useMutation({
    mutationFn: ({ id, archive }: { id: string; archive: boolean }) =>
      apiFetch<Platform>(`/api/platforms/${id}/${archive ? "archive" : "unarchive"}`, { method: "POST" }),
    onSuccess: invalidate,
  });
}

export function useDeletePlatform() {
  const invalidate = useInvalidatePlatforms();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/platforms/${id}`, { method: "DELETE" }),
    onSuccess: invalidate,
  });
}
