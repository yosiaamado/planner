import { useMutation, useQuery } from "@tanstack/react-query";
import { apiFetch } from "./client";
import { queryKeys } from "./query-keys";

export type User = { id: string; email: string; name: string };

export function login(body: { email: string; password: string }) {
  return apiFetch<{ user: User }>("/api/auth/login", { method: "POST", json: body });
}

export function useLogin() {
  return useMutation({ mutationFn: login });
}

export function register(body: { email: string; password: string; name?: string; website: string }) {
  return apiFetch<{ user: User }>("/api/auth/register", { method: "POST", json: body });
}

export function useRegister() {
  return useMutation({ mutationFn: register });
}

export function useMe() {
  return useQuery({
    queryKey: queryKeys.me,
    queryFn: () => apiFetch<{ user: User; sessionId: string }>("/api/auth/me"),
    staleTime: 5 * 60_000,
  });
}

export function logout() {
  return apiFetch<void>("/api/auth/logout", { method: "POST" });
}

export function logoutAll() {
  return apiFetch<void>("/api/auth/logout-all", { method: "POST" });
}
