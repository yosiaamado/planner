/** Vertical fade from the series colour to transparent; reference it as `fill="url(#id)"`. Place inside a chart's <defs>. */
export function AreaGradient({ id, color = "var(--chart-1)" }: { id: string; color?: string }) {
  return (
    <linearGradient id={id} x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" style={{ stopColor: color, stopOpacity: "var(--chart-fill-top)" }} />
      <stop offset="100%" style={{ stopColor: color, stopOpacity: 0 }} />
    </linearGradient>
  );
}
