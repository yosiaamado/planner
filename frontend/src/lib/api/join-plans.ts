import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { invalidateMoney, queryKeys } from "./query-keys";
import type { DateStr } from "./types";

export type JoinPlanPeran = "pemilik" | "anggota";
export type JoinPlanMemberStatus = "aktif" | "keluar" | "dikeluarkan" | "rencana_dihapus";

export type JoinPlanSummary = {
  id: string;
  nama: string;
  emoji: string | null;
  warna: string | null;
  target: number;
  targetTanggal: DateStr | null;
  total: number;
  persen: number;
  tercapai: boolean;
  saldoSaya: number;
  peranSaya: JoinPlanPeran;
  jumlahAnggota: number;
};

export type JoinPlanRiwayat = {
  nama: string;
  emoji: string | null;
  status: Exclude<JoinPlanMemberStatus, "aktif">;
  berakhir: DateStr;
  totalSetor: number;
  totalTarik: number;
};

export type JoinPlanList = { aktif: JoinPlanSummary[]; riwayat: JoinPlanRiwayat[]; maksAnggota: number };

export type JoinPlanMember = {
  id: string;
  nama: string;
  peran: JoinPlanPeran;
  status: Exclude<JoinPlanMemberStatus, "rencana_dihapus">;
  saldo: number;
  totalSetor: number;
  totalTarik: number;
  bergabung: DateStr;
  saya: boolean;
};

export type JoinPlanEntry = {
  id: string;
  memberId: string;
  nama: string;
  tipe: "setor" | "tarik";
  nominal: number;
  tanggal: DateStr;
  keterangan: string | null;
  sistem: boolean;
  milikSaya: boolean;
  bisaDihapus: boolean;
  createdAt: string;
};

export type JoinPlanDetail = JoinPlanSummary & {
  memberIdSaya: string;
  maksAnggota: number;
  anggota: JoinPlanMember[];
  riwayat: JoinPlanEntry[];
};

export type JoinPlanInput = { nama: string; target: number; targetTanggal?: DateStr | null; emoji?: string | null; warna?: string | null };
export type JoinPlanEmail = { id: string; email: string; status: "menunggu" | "bergabung"; ditambahkan: string };
export type JoinPlanEmails = { emails: JoinPlanEmail[]; maks: number };
export type JoinPlanInvite = { kode: string; path: string; kedaluwarsa: string; dibuat: string };

export function useJoinPlans() {
  return useQuery({ queryKey: queryKeys.joinPlans, queryFn: () => apiFetch<JoinPlanList>("/api/join-plans") });
}

export function useJoinPlan(id: string) {
  return useQuery({ queryKey: queryKeys.joinPlan(id), queryFn: () => apiFetch<JoinPlanDetail>(`/api/join-plans/${id}`), retry: false });
}

export function useCreateJoinPlan() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: JoinPlanInput & { namaTampilan?: string | null }) => apiFetch<JoinPlanDetail>("/api/join-plans", { method: "POST", json: body }),
    onSuccess: () => Promise.all([invalidateMoney(qc), qc.invalidateQueries({ queryKey: queryKeys.me })]),
  });
}

export function useUpdateJoinPlan(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: JoinPlanInput) => apiFetch<JoinPlanDetail>(`/api/join-plans/${id}`, { method: "PUT", json: body }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export function useDeleteJoinPlan(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: () => apiFetch<void>(`/api/join-plans/${id}`, { method: "DELETE" }),
    onSuccess: () => {
      qc.removeQueries({ queryKey: queryKeys.joinPlan(id) });
      return invalidateMoney(qc);
    },
  });
}

export function useCreateJoinPlanEntry(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: { tipe: "setor" | "tarik"; nominal: number; keterangan?: string | null; idempotencyKey: string }) =>
      apiFetch<JoinPlanEntry>(`/api/join-plans/${id}/entries`, { method: "POST", json: body }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export function useDeleteJoinPlanEntry(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (entryId: string) => apiFetch<void>(`/api/join-plans/${id}/entries/${entryId}`, { method: "DELETE" }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export function useLeaveJoinPlan(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: () => apiFetch<{ dikembalikan: number }>(`/api/join-plans/${id}/keluar`, { method: "POST" }),
    onSuccess: () => {
      qc.removeQueries({ queryKey: queryKeys.joinPlan(id) });
      return invalidateMoney(qc);
    },
  });
}

export function useRemoveJoinPlanMember(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (memberId: string) => apiFetch<{ dikembalikan: number }>(`/api/join-plans/${id}/members/${memberId}`, { method: "DELETE" }),
    onSuccess: () => invalidateMoney(qc),
  });
}

export function useJoinPlanInvite(id: string, enabled: boolean) {
  return useQuery({
    queryKey: queryKeys.joinPlanInvite(id),
    queryFn: () => apiFetch<{ undangan: JoinPlanInvite | null }>(`/api/join-plans/${id}/invite`),
    enabled,
  });
}

export function useCreateJoinPlanInvite(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: () => apiFetch<{ undangan: JoinPlanInvite }>(`/api/join-plans/${id}/invite`, { method: "POST" }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.joinPlanInvite(id) }),
  });
}

export function useRevokeJoinPlanInvite(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: () => apiFetch<void>(`/api/join-plans/${id}/invite`, { method: "DELETE" }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.joinPlanInvite(id) }),
  });
}

export function useJoinPlanEmails(id: string) {
  return useQuery({ queryKey: queryKeys.joinPlanEmails(id), queryFn: () => apiFetch<JoinPlanEmails>(`/api/join-plans/${id}/emails`) });
}

export function useAddJoinPlanEmail(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (email: string) => apiFetch<JoinPlanEmail>(`/api/join-plans/${id}/emails`, { method: "POST", json: { email } }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.joinPlanEmails(id) }),
  });
}

export function useRemoveJoinPlanEmail(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (emailId: string) => apiFetch<void>(`/api/join-plans/${id}/emails/${emailId}`, { method: "DELETE" }),
    onSuccess: () => qc.invalidateQueries({ queryKey: queryKeys.joinPlanEmails(id) }),
  });
}
