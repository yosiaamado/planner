"use client";

import { usePathname } from "next/navigation";
import { PillTabs } from "@/components/ui/pill-tabs";
import { useAppMode } from "@/lib/app-mode";
import { isActive, navFor } from "./nav-items";

export function BottomNav() {
  const pathname = usePathname();
  const items = navFor(useAppMode()).map((i) => ({ ...i, active: isActive(pathname, i.href) }));
  return (
    <div className="glass fixed inset-x-3 bottom-[calc(0.75rem+env(safe-area-inset-bottom))] z-40 mx-auto max-w-md rounded-full border border-border-strong p-1.5 shadow-2xl lg:hidden">
      <PillTabs items={items} label="Navigasi utama" variant="dock" />
    </div>
  );
}
