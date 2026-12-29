"use client";

import type { LucideIcon } from "lucide-react";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { cn } from "@/lib/utils";
import { HoverMenu, type HoverMenuItem } from "./hover-menu";

export type PillTab = { href: string; label: string; icon?: LucideIcon; active?: boolean; menu?: HoverMenuItem[] };

type Box = { x: number; y: number; w: number; h: number };

/** Route tabs with one filled pill that slides to the current item. `dock` stacks icon over label for the mobile bar. */
export function PillTabs({
  items,
  label,
  variant = "top",
  className,
}: {
  items: PillTab[];
  label: string;
  variant?: "top" | "dock";
  className?: string;
}) {
  const listRef = useRef<HTMLUListElement>(null);
  const itemRefs = useRef<(HTMLLIElement | null)[]>([]);
  const [box, setBox] = useState<Box | null>(null);
  const activeIndex = items.findIndex((i) => i.active);

  useEffect(() => {
    const list = listRef.current;
    if (!list || typeof ResizeObserver === "undefined") return;
    const measure = () => {
      const el = itemRefs.current[activeIndex];
      setBox(el ? { x: el.offsetLeft, y: el.offsetTop, w: el.offsetWidth, h: el.offsetHeight } : null);
    };
    const ro = new ResizeObserver(measure);
    ro.observe(list);
    return () => ro.disconnect();
  }, [activeIndex, items.length]);

  const sliding = box !== null && activeIndex >= 0;
  const dock = variant === "dock";

  return (
    <nav aria-label={label} className={className}>
      <ul ref={listRef} className={cn("relative flex items-center", dock ? "gap-0.5" : "gap-1")}>
        {sliding ? (
          <li
            aria-hidden
            className="pointer-events-none absolute left-0 top-0 rounded-full bg-accent shadow-[0_6px_20px_-8px_var(--accent)] transition-[transform,width] duration-300 ease-[cubic-bezier(0.3,1,0.3,1)]"
            style={{ width: box.w, height: box.h, transform: `translate(${box.x}px, ${box.y}px)` }}
          />
        ) : null}
        {items.map((item, i) => {
          const itemClass = cn(
            "relative flex items-center justify-center rounded-full font-medium transition-[color,transform] duration-150 active:scale-95",
            dock ? "min-h-14 w-full flex-col gap-0.5 text-[11px] leading-none" : "h-11 gap-2 px-4 text-sm",
            item.active ? cn("text-accent-fg", !sliding && "bg-accent") : "text-muted hover:text-text",
          );
          const content = (
            <>
              {item.icon ? <item.icon className={dock ? "size-5" : "size-4"} aria-hidden /> : null}
              {item.label}
            </>
          );
          return (
          <li
            key={item.href}
            ref={(el) => {
              itemRefs.current[i] = el;
            }}
            className={dock ? "flex-1" : undefined}
          >
            {item.menu ? (
              <HoverMenu label={item.label} items={item.menu} className={itemClass}>
                {content}
              </HoverMenu>
            ) : (
              <Link href={item.href} aria-current={item.active ? "page" : undefined} className={itemClass}>
                {content}
              </Link>
            )}
          </li>
          );
        })}
      </ul>
    </nav>
  );
}
