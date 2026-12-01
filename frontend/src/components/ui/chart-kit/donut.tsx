import { cn } from "@/lib/utils";
import { SERIES } from "./series";

export type DonutDatum = { key: string; value: number; color?: string };

/** Ring with gaps between segments. Colours repeat nothing on their own: pair it with a legend list that names each value. */
export function Donut({
  data,
  size = 168,
  thickness = 20,
  gap = 5,
  children,
  className,
}: {
  data: DonutDatum[];
  size?: number;
  thickness?: number;
  gap?: number;
  children?: React.ReactNode;
  className?: string;
}) {
  const total = data.reduce((s, d) => s + Math.max(0, d.value), 0);
  const r = (size - thickness) / 2;
  const C = 2 * Math.PI * r;
  let start = 0;

  return (
    <div className={cn("relative shrink-0", className)} style={{ width: size, height: size }}>
      <svg viewBox={`0 0 ${size} ${size}`} aria-hidden className="anim-sweep size-full -rotate-90">
        <circle cx={size / 2} cy={size / 2} r={r} fill="none" strokeWidth={thickness} style={{ stroke: "var(--surface-2)" }} />
        {total > 0
          ? data.map((d, i) => {
              const len = (Math.max(0, d.value) / total) * C;
              const seg = (
                <circle
                  key={d.key}
                  cx={size / 2}
                  cy={size / 2}
                  r={r}
                  fill="none"
                  strokeWidth={thickness}
                  strokeDasharray={`${Math.max(0, len - (data.length > 1 ? gap : 0))} ${C}`}
                  strokeDashoffset={-start}
                  style={{ stroke: d.color ?? SERIES[i % SERIES.length] }}
                />
              );
              start += len;
              return seg;
            })
          : null}
      </svg>
      <div className="absolute inset-0 flex flex-col items-center justify-center text-center">{children}</div>
    </div>
  );
}
