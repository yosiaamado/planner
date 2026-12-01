export const SERIES = ["var(--chart-1)", "var(--chart-2)", "var(--chart-3)", "var(--chart-4)", "var(--chart-5)"] as const;
export const SERIES_OTHER = "var(--chart-other)";

export const AXIS_TICK = { fill: "var(--text-muted)", fontSize: 12 } as const;
export const GRID_STROKE = "var(--chart-grid)";

/** Put on a Recharts wrapper to give its area/line stroke the soft accent glow (see .chart-glow in globals.css). */
export const CHART_GLOW_CLASS = "chart-glow";
