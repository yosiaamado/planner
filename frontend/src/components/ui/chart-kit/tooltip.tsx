type Cursorish = { points?: { x: number; y: number }[]; x?: number; y?: number; height?: number };

/** Vertical capsule behind the active point; use as `<Tooltip cursor={<CapsuleCursor />} />`. */
export function CapsuleCursor({ points, x, y, height }: Cursorish) {
  const cx = points?.[0]?.x ?? x;
  if (cx === undefined) return null;
  const top = points?.[0]?.y ?? y ?? 0;
  const bottom = points?.[1]?.y ?? top + (height ?? 0);
  const w = 26;
  return (
    <rect
      x={cx - w / 2}
      y={top}
      width={w}
      height={Math.max(0, bottom - top)}
      rx={w / 2}
      style={{ fill: "var(--accent)", fillOpacity: 0.16, stroke: "var(--accent)", strokeOpacity: 0.28 }}
    />
  );
}

/** Floating dark pill (light pill in dark theme) that carries the exact value and period. */
export function PillTooltip<T>({ active, payload, render }: { active?: boolean; payload?: { payload: T }[]; render: (point: T) => React.ReactNode }) {
  if (!active || !payload?.length) return null;
  return (
    <div className="flex items-center gap-2 whitespace-nowrap rounded-full bg-tooltip px-3.5 py-2 text-xs font-medium text-tooltip-fg shadow-xl">
      {render(payload[0].payload)}
    </div>
  );
}
