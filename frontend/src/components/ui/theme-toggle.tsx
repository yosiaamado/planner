"use client";

import { Monitor, Moon, Sun } from "lucide-react";
import { useSyncExternalStore } from "react";
import { getStoredTheme, setTheme, subscribeTheme, type ThemeMode } from "@/lib/theme";
import { SegmentedControl, type SegmentOption } from "./segmented-control";

export function useTheme() {
  const mode = useSyncExternalStore(subscribeTheme, getStoredTheme, () => "system" as ThemeMode);
  return { mode, setMode: setTheme };
}

const OPTIONS: SegmentOption<ThemeMode>[] = [
  { value: "system", label: "Sistem", icon: <Monitor className="size-4" aria-hidden />, iconOnly: true },
  { value: "light", label: "Terang", icon: <Sun className="size-4" aria-hidden />, iconOnly: true },
  { value: "dark", label: "Gelap", icon: <Moon className="size-4" aria-hidden />, iconOnly: true },
];

/** Applies the theme as a circle growing from the clicked button where View Transitions exist. */
function change(mode: ThemeMode, from: HTMLElement) {
  const doc = document as Document & { startViewTransition?: (cb: () => void) => { ready: Promise<void> } };
  const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  if (!doc.startViewTransition || reduced) {
    setTheme(mode);
    return;
  }
  const r = from.getBoundingClientRect();
  const x = r.left + r.width / 2;
  const y = r.top + r.height / 2;
  const radius = Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y));
  const t = doc.startViewTransition(() => setTheme(mode));
  void t.ready
    .then(() =>
      document.documentElement.animate(
        { clipPath: [`circle(0px at ${x}px ${y}px)`, `circle(${radius}px at ${x}px ${y}px)`] },
        { duration: 500, easing: "ease-in-out", pseudoElement: "::view-transition-new(root)" },
      ),
    )
    .catch(() => {});
}

export function ThemeToggle({ className }: { className?: string }) {
  const { mode } = useTheme();
  return <SegmentedControl label="Tema" options={OPTIONS} value={mode} onChange={change} className={className} />;
}
