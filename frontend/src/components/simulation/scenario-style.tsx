// Dash patterns keep the lines distinguishable without colour.
const STYLES = [
  { stroke: "var(--chart-1)", dash: undefined },
  { stroke: "var(--text)", dash: "6 3" },
  { stroke: "var(--text-muted)", dash: "2 3" },
  { stroke: "var(--warning)", dash: "10 3 2 3" },
] as const;

export function scenarioStyle(i: number) {
  return STYLES[i % STYLES.length];
}

export function ScenarioSwatch({ index }: { index: number }) {
  const s = scenarioStyle(index);
  return (
    <svg aria-hidden width="24" height="4" className="shrink-0">
      <line x1="1" y1="2" x2="23" y2="2" stroke={s.stroke} strokeWidth="2.5" strokeLinecap="round" strokeDasharray={s.dash} />
    </svg>
  );
}
