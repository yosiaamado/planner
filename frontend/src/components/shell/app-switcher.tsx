"use client";

import { useRouter } from "next/navigation";
import { setStoredMode, useAppMode, useModeRedirect, type AppMode } from "@/lib/app-mode";
import { cn } from "@/lib/utils";

const OPTIONS: { mode: AppMode; label: string; short: string; href: string }[] = [
  { mode: "planner", label: "Debt Planner", short: "Planner", href: "/" },
  { mode: "daily", label: "Daily Budget", short: "Daily", href: "/daily" },
];

export function AppSwitcher({ className }: { className?: string }) {
  const router = useRouter();
  const mode = useAppMode();

  function choose(next: (typeof OPTIONS)[number]) {
    if (next.mode === mode) return;
    setStoredMode(next.mode);
    router.push(next.href);
  }

  return (
    <div role="group" aria-label="Mode aplikasi" className={cn("inline-flex items-center gap-1 rounded-full border border-border bg-surface-2 p-1", className)}>
      {OPTIONS.map((o) => {
        const on = o.mode === mode;
        return (
          <button
            key={o.mode}
            type="button"
            aria-pressed={on}
            aria-label={o.label}
            onClick={() => choose(o)}
            className={cn(
              "h-11 rounded-full px-3 text-sm font-medium transition-[background-color,color,transform] duration-150 active:scale-95 md:px-4",
              on ? "bg-accent text-accent-fg" : "text-muted hover:text-text",
            )}
          >
            <span aria-hidden className="md:hidden">
              {o.short}
            </span>
            <span aria-hidden className="hidden md:inline">
              {o.label}
            </span>
          </button>
        );
      })}
    </div>
  );
}

export function ModeRedirect() {
  useModeRedirect();
  return null;
}
