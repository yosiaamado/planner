import { cn } from "@/lib/utils";

/** Half-ring of rounded radial segments; `children` is the centred readout (e.g. the percentage). */
export function Gauge({
  value,
  max,
  segments = 28,
  children,
  className,
}: {
  value: number;
  max: number;
  segments?: number;
  children?: React.ReactNode;
  className?: string;
}) {
  const frac = max > 0 ? Math.min(1, Math.max(0, value / max)) : 0;
  const filled = Math.round(frac * segments);
  const cx = 110;
  const cy = 104;
  const r1 = 66;
  const r2 = 94;

  return (
    <div className={cn("relative mx-auto w-full max-w-72", className)}>
      <svg viewBox="0 0 220 112" aria-hidden className="block w-full overflow-visible">
        {Array.from({ length: segments }, (_, i) => {
          const a = Math.PI * (1 - (i + 0.5) / segments);
          const on = i < filled;
          return (
            <line
              key={i}
              x1={cx + r1 * Math.cos(a)}
              y1={cy - r1 * Math.sin(a)}
              x2={cx + r2 * Math.cos(a)}
              y2={cy - r2 * Math.sin(a)}
              strokeWidth={6}
              strokeLinecap="round"
              className="anim-seg"
              style={{ stroke: on ? "var(--chart-1)" : "var(--surface-3)", ["--s" as string]: i }}
            />
          );
        })}
      </svg>
      <div className="absolute inset-x-0 bottom-0 flex flex-col items-center text-center">{children}</div>
    </div>
  );
}
