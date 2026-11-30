import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";

export type Session = {
  id: string;
  deviceLabel: string;
  userAgent: string;
  ipLast: string;
  createdAt: string;
  lastSeenAt: string;
  current: boolean;
};

export function useSessions() {
  return useQuery({ queryKey: queryKeys.sessions, queryFn: () => apiFetch<Session[]>("/api/sessions") });
}

export function useRevokeSession() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/sessions/${id}`, { method: "DELETE" }),
    onSettled: () => qc.invalidateQueries({ queryKey: queryKeys.sessions }),
  });
}
