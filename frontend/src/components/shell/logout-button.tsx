"use client";

import { useQueryClient, type QueryClient } from "@tanstack/react-query";
import { LogOut } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { logout } from "@/lib/api/auth";
import { describeError } from "@/lib/api/errors";

export function useLogout(router: ReturnType<typeof useRouter>, qc: QueryClient) {
  const [pending, setPending] = useState(false);

  async function onLogout() {
    setPending(true);
    try {
      await logout();
      navigator.serviceWorker?.controller?.postMessage({ type: "CLEAR_API_CACHE" });
      qc.clear();
      router.replace("/login");
    } catch (e) {
      toast.error(describeError(e));
      setPending(false);
    }
  }

  return { pending, onLogout };
}

export function LogoutButton() {
  const { pending, onLogout } = useLogout(useRouter(), useQueryClient());
  return (
    <Button variant="secondary" className="w-full" onClick={onLogout} disabled={pending}>
      <LogOut className="size-4" aria-hidden />
      {pending ? "Keluar…" : "Keluar dari perangkat ini"}
    </Button>
  );
}
