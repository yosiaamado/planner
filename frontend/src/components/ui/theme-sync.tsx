"use client";

import { usePathname } from "next/navigation";
import { useEffect } from "react";
import { applyTheme, getStoredTheme } from "@/lib/theme";

export function ThemeSync() {
  const pathname = usePathname();
  // Re-applied per route because Next may re-emit the theme-color tags on client navigation.
  useEffect(() => {
    applyTheme(getStoredTheme());
  }, [pathname]);
  return null;
}
