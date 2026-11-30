"use client";

import { useQueryClient } from "@tanstack/react-query";
import { LogOut } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { logout } from "@/lib/api/auth";
import { describeError } from "@/lib/api/errors";

export function LogoutButton() {
  const router = useRouter();
  const qc = useQueryClient();
  const [pending, setPending] = useState(false);

  async function onClick() {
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

  return (
    <Button variant="secondary" className="w-full" onClick={onClick} disabled={pending}>
      <LogOut className="size-4" aria-hidden />
      {pending ? "Keluar…" : "Keluar dari perangkat ini"}
    </Button>
  );
}
