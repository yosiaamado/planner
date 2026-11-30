"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { cn } from "@/lib/utils";
import { LogoutButton } from "./logout-button";
import { MAIN_NAV, MORE_NAV, isActive, type NavItem } from "./nav-items";

function NavLink({ item, pathname }: { item: NavItem; pathname: string }) {
  const active = isActive(pathname, item.href);
  return (
    <Link
      href={item.href}
      aria-current={active ? "page" : undefined}
      className={cn(
        "flex min-h-11 items-center gap-3 rounded-lg px-3 text-sm font-medium transition-colors",
        active ? "bg-accent-soft text-accent-text" : "text-muted hover:bg-surface-2 hover:text-text",
      )}
    >
      <item.icon className="size-5" aria-hidden />
      {item.label}
    </Link>
  );
}

export function Sidebar() {
  const pathname = usePathname();
  return (
    <aside className="fixed inset-y-0 left-0 hidden w-64 flex-col gap-6 border-r border-border bg-surface px-4 py-6 lg:flex">
      <div className="flex items-center gap-3 px-2">
        <span className="flex size-9 items-center justify-center rounded-lg bg-accent text-accent-fg" aria-hidden>
          <svg viewBox="0 0 24 24" className="size-5" fill="currentColor"><rect x="4" y="13" width="4" height="7" rx="1" /><rect x="10" y="9" width="4" height="11" rx="1" /><rect x="16" y="4" width="4" height="16" rx="1" /></svg>
        </span>
        <span className="text-lg font-semibold">Planner</span>
      </div>
      <nav aria-label="Navigasi utama" className="flex flex-1 flex-col gap-6 overflow-y-auto">
        <ul className="space-y-1">
          {MAIN_NAV.filter((i) => i.href !== "/lainnya").map((item) => (
            <li key={item.href}>
              <NavLink item={item} pathname={pathname} />
            </li>
          ))}
        </ul>
        <div>
          <p className="mb-2 px-3 text-xs font-medium uppercase tracking-wider text-muted">Lainnya</p>
          <ul className="space-y-1">
            {MORE_NAV.map((item) => (
              <li key={item.href}>
                <NavLink item={item} pathname={pathname} />
              </li>
            ))}
          </ul>
        </div>
      </nav>
      <div className="border-t border-border pt-4">
        <LogoutButton />
      </div>
    </aside>
  );
}
