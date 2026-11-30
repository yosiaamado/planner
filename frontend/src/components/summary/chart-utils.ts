import { useSyncExternalStore } from "react";

const REDUCED = "(prefers-reduced-motion: reduce)";

export function useReducedMotion(): boolean {
  return useSyncExternalStore(
    (cb) => {
      const mq = window.matchMedia(REDUCED);
      mq.addEventListener("change", cb);
      return () => mq.removeEventListener("change", cb);
    },
    () => window.matchMedia(REDUCED).matches,
    () => false,
  );
}

export const AXIS_TICK = { fill: "var(--text-muted)", fontSize: 12 } as const;

export function niceDomain(step: number, floorAtZero: boolean, minRef = 0, maxRef = 0): [(min: number) => number, (max: number) => number] {
  return [
    (min) => (floorAtZero ? 0 : Math.floor(Math.min(min, minRef) / step) * step),
    (max) => Math.ceil(Math.max(max, maxRef) / step) * step,
  ];
}
