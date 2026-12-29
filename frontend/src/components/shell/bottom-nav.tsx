"use client";

import { usePathname } from "next/navigation";
import { PillTabs } from "@/components/ui/pill-tabs";
import { useAppMode } from "@/lib/app-mode";
import { useMediaQuery } from "@/lib/use-media-query";
import { isActive, MORE_NAV, navFor } from "./nav-items";

export function BottomNav() {
  const pathname = usePathname();
  // Touch screens cannot hover, so there "Lainnya" stays a link to its own page.
  const canHover = useMediaQuery("(hover: hover) and (pointer: fine)");
  const items = navFor(useAppMode()).map((i) => ({
    ...i,
    active: isActive(pathname, i.href),
    menu: canHover && i.href === "/lainnya" ? MORE_NAV.map((m) => ({ ...m, active: isActive(pathname, m.href) })) : undefined,
  }));
  return (
    <div className="glass fixed inset-x-3 bottom-[calc(0.75rem+env(safe-area-inset-bottom))] z-40 mx-auto max-w-md rounded-full border border-border-strong p-1.5 shadow-2xl">
      <PillTabs items={items} label="Navigasi utama" variant="dock" />
    </div>
  );
}
