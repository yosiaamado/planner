"use client";

import { ChevronDown } from "lucide-react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useId, useRef, useState } from "react";
import { cn } from "@/lib/utils";
import { MORE_NAV, isActive } from "./nav-items";

/** Desktop "Lainnya" disclosure: the secondary pages that don't fit in the pill tabs. */
export function MoreMenu() {
  const pathname = usePathname();
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const panelId = useId();
  const active = isActive(pathname, "/lainnya");

  useEffect(() => {
    if (!open) return;
    const onPointer = (e: PointerEvent) => {
      if (!rootRef.current?.contains(e.target as Node)) setOpen(false);
    };
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== "Escape") return;
      setOpen(false);
      triggerRef.current?.focus();
    };
    document.addEventListener("pointerdown", onPointer);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onPointer);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  return (
    <div ref={rootRef} className="relative">
      <button
        ref={triggerRef}
        type="button"
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => setOpen((o) => !o)}
        className={cn(
          "flex h-11 items-center gap-2 rounded-full px-4 text-sm font-medium transition-[background-color,color,transform] duration-150 active:scale-95",
          active ? "bg-accent text-accent-fg" : "text-muted hover:text-text",
        )}
      >
        Lainnya
        <ChevronDown className={cn("size-4 transition-transform duration-200", open && "rotate-180")} aria-hidden />
      </button>
      {open ? (
        <ul
          id={panelId}
          className="anim-sheet absolute right-0 top-full z-50 mt-3 w-80 space-y-0.5 rounded-3xl border border-border-strong bg-surface p-2 shadow-2xl"
        >
          {MORE_NAV.map((item) => (
            <li key={item.href}>
              <Link
                href={item.href}
                aria-current={isActive(pathname, item.href) ? "page" : undefined}
                onClick={() => setOpen(false)}
                className="flex min-h-14 items-center gap-3 rounded-2xl px-3 py-2 transition-colors hover:bg-surface-2 aria-[current=page]:bg-accent-soft"
              >
                <span className="flex size-9 shrink-0 items-center justify-center rounded-full bg-surface-2 text-accent-text">
                  <item.icon className="size-4" aria-hidden />
                </span>
                <span className="min-w-0">
                  <span className="block text-sm font-medium">{item.label}</span>
                  {item.description ? <span className="block truncate text-xs text-muted">{item.description}</span> : null}
                </span>
              </Link>
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
