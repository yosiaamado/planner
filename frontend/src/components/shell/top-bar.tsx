"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useAppMode } from "@/lib/app-mode";
import { PillTabs } from "@/components/ui/pill-tabs";
import { ThemeToggle } from "@/components/ui/theme-toggle";
import { CatatButton } from "./catat-fab";
import { LogoutButton } from "./logout-button";
import { AppSwitcher } from "./app-switcher";
import { isActive, navFor } from "./nav-items";
import { MoreMenu } from "./more-menu";
import { NotificationBell } from "./notification-bell";

export function BrandMark() {
  const daily = useAppMode() === "daily";
  return (
    <Link href={daily ? "/daily" : "/"} className="flex items-center gap-2.5 rounded-full pr-2 text-base font-semibold tracking-tight">
      <span className="flex size-10 items-center justify-center rounded-full bg-accent text-accent-fg shadow-[0_6px_20px_-8px_var(--accent)]" aria-hidden>
        <svg viewBox="0 0 24 24" className="size-5" fill="currentColor">
          <rect x="4" y="13" width="4" height="7" rx="1.5" />
          <rect x="10" y="9" width="4" height="11" rx="1.5" />
          <rect x="16" y="4" width="4" height="16" rx="1.5" />
        </svg>
      </span>
      <span className="sr-only xl:not-sr-only">{daily ? "Daily Budget" : "Debt Planner"}</span>
    </Link>
  );
}

export function TopBar() {
  const pathname = usePathname();
  const daily = useAppMode() === "daily";
  const tabs = navFor(daily ? "daily" : "planner")
    .filter((i) => i.href !== "/lainnya")
    .map((i) => ({ ...i, active: isActive(pathname, i.href) }));

  return (
    <header className="sticky top-0 z-40 px-3 pt-3 lg:px-6 lg:pt-4">
      <div className="glass mx-auto flex h-16 max-w-[1280px] items-center gap-3 rounded-3xl border border-border px-3 shadow-card lg:h-[76px] lg:px-4">
        <BrandMark />
        <AppSwitcher />
        <div className="hidden flex-1 justify-center lg:flex">
          <div className="flex items-center gap-1 rounded-full border border-border bg-surface-2 p-1">
            <PillTabs items={tabs} label="Navigasi utama" />
            {daily ? null : <MoreMenu />}
          </div>
        </div>
        <div className="ml-auto flex items-center gap-2">
          <div data-testid="topbar-secondary" className="hidden items-center gap-2 sm:flex">
            <ThemeToggle />
          </div>
          <NotificationBell />
          <CatatButton />
          <div data-testid="topbar-secondary" className="hidden sm:block">
            <LogoutButton variant="icon" />
          </div>
        </div>
      </div>
    </header>
  );
}
