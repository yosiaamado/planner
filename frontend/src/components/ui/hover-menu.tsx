"use client";

import * as Popover from "@radix-ui/react-popover";
import type { LucideIcon } from "lucide-react";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { cn } from "@/lib/utils";

export type HoverMenuItem = { href: string; label: string; icon: LucideIcon; description?: string; active?: boolean };

const CLOSE_DELAY = 180;

/** A button that lists links on hover, click or keyboard. Render it only where a real pointer can hover. */
export function HoverMenu({ label, items, className, children }: { label: string; items: HoverMenuItem[]; className?: string; children: React.ReactNode }) {
  const [open, setOpen] = useState(false);
  const button = useRef<HTMLButtonElement>(null);
  const list = useRef<HTMLUListElement>(null);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const byHover = useRef(false);

  useEffect(() => () => clearTimeout(timer.current), []);

  function enter() {
    clearTimeout(timer.current);
    if (open) return;
    byHover.current = true;
    setOpen(true);
  }

  function leave() {
    clearTimeout(timer.current);
    timer.current = setTimeout(() => setOpen(false), CLOSE_DELAY);
  }

  return (
    <Popover.Root open={open} onOpenChange={setOpen}>
      <Popover.Anchor asChild>
        <button
          ref={button}
          type="button"
          aria-haspopup="dialog"
          aria-expanded={open}
          onPointerEnter={enter}
          onPointerLeave={leave}
          onClick={() => {
            // A mouse is already hovering here, so its click must not close what hover just opened.
            if (!open) byHover.current = false;
            setOpen(true);
          }}
          className={className}
        >
          {children}
        </button>
      </Popover.Anchor>
      <Popover.Portal>
        <Popover.Content
          aria-label={label}
          side="top"
          align="end"
          sideOffset={12}
          collisionPadding={8}
          onPointerEnter={enter}
          onPointerLeave={leave}
          onOpenAutoFocus={(e) => {
            // Radix skips links when it picks what to focus, so choose the first one here. Hover leaves focus alone.
            e.preventDefault();
            if (!byHover.current) list.current?.querySelector("a")?.focus();
          }}
          onCloseAutoFocus={(e) => {
            e.preventDefault();
            if (!byHover.current) button.current?.focus();
          }}
          onInteractOutside={(e) => {
            if (button.current?.contains(e.target as Node)) e.preventDefault();
          }}
          className="anim-overlay z-50 w-80 rounded-3xl border border-border-strong bg-surface p-2 text-text shadow-xl"
        >
          <ul ref={list}>
            {items.map((item) => (
              <li key={item.href}>
                <Link
                  href={item.href}
                  aria-current={item.active ? "page" : undefined}
                  onClick={() => {
                    byHover.current = true;
                    setOpen(false);
                  }}
                  className={cn("flex min-h-12 items-center gap-3 rounded-2xl px-3 py-2 transition-colors hover:bg-surface-2", item.active && "bg-accent-soft")}
                >
                  <item.icon className={cn("size-5 shrink-0", item.active ? "text-accent-text" : "text-muted")} aria-hidden />
                  <span className="min-w-0 flex-1">
                    <span className="block text-sm font-medium">{item.label}</span>
                    {item.description ? <span className="block truncate text-xs text-muted">{item.description}</span> : null}
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  );
}
