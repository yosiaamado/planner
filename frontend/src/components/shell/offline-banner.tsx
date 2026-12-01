"use client";

import { WifiOff } from "lucide-react";
import { useEffect, useState } from "react";
import { clientState, CACHE_EVENT } from "@/lib/api/client";
import { formatClock } from "@/lib/format";

export function OfflineBanner() {
  const [offline, setOffline] = useState(false);
  const [cachedAt, setCachedAt] = useState<string | null>(null);

  useEffect(() => {
    const sync = () => {
      setOffline(navigator.onLine === false);
      setCachedAt(clientState.lastResponseFromCache);
    };
    sync();
    window.addEventListener("online", sync);
    window.addEventListener("offline", sync);
    window.addEventListener(CACHE_EVENT, sync);
    return () => {
      window.removeEventListener("online", sync);
      window.removeEventListener("offline", sync);
      window.removeEventListener(CACHE_EVENT, sync);
    };
  }, []);

  if (!offline && !cachedAt) return null;
  const when = cachedAt ? formatClock(cachedAt) : "";
  return (
    <div role="status" className="mx-3 mt-3 flex items-center justify-center gap-2 rounded-2xl border border-border bg-warning-soft px-4 py-2 text-sm font-medium text-warning lg:mx-auto lg:max-w-[1280px]">
      <WifiOff className="size-4 shrink-0" aria-hidden />
      <span>{when ? `Offline · data per ${when}` : "Offline · tidak dapat menyimpan perubahan"}</span>
    </div>
  );
}
