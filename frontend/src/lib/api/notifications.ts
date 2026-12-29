import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";
import type { DateStr, Month } from "./types";

export type NotificationItem = {
  id: string;
  tipe: string;
  judul: string;
  pesan: string;
  link: string | null;
  dibaca: boolean;
  dibuat: string;
};

export type OverdueBill = { platformId: string; platformName: string; bulan: Month; jatuhTempo: DateStr; sisa: number };

export function useUnreadCount() {
  return useQuery({
    queryKey: queryKeys.notificationCount,
    queryFn: () => apiFetch<{ belumDibaca: number; terlambat: number }>("/api/notifications/unread-count"),
    refetchInterval: 60_000,
    refetchOnWindowFocus: true,
    retry: false,
  });
}

export function useNotifications(enabled: boolean) {
  return useQuery({
    queryKey: queryKeys.notifications,
    queryFn: () => apiFetch<{ items: NotificationItem[]; belumDibaca: number; terlambat: OverdueBill[] }>("/api/notifications?limit=30"),
    enabled,
    retry: false,
  });
}

export function useMarkNotificationRead() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => apiFetch<void>(`/api/notifications/${id}/read`, { method: "POST" }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.notifications }),
  });
}

export function useMarkAllNotificationsRead() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: () => apiFetch<void>("/api/notifications/read-all", { method: "POST" }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.notifications }),
  });
}
