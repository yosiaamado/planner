import { cn } from "@/lib/utils";

/** One square of a heatmap: level 0-4 in accent intensity, `null` for "no data" (hatched). */
export function HeatCell({ level, className, title }: { level: 0 | 1 | 2 | 3 | 4 | null; className?: string; title?: string }) {
  return (
    <div
      title={title}
      className={cn("aspect-square rounded-lg", level === null && "hatch border border-border", className)}
      style={level === null ? undefined : { background: `color-mix(in srgb, var(--chart-1) ${level * 25}%, var(--surface-2))` }}
    />
  );
}
