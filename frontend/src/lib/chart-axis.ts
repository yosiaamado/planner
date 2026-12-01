const STEPS = [1, 2, 5, 10, 20, 50, 100, 200, 500].map((n) => n * 1_000_000);

/** Round-number Y axis (always including 0 and the buffer line) with at most `maxTicks` labels. */
export function niceAxis(min: number, max: number, floor = 0, maxTicks = 6): { domain: [number, number]; ticks: number[] } {
  const lo = Math.min(min, 0);
  const hi = Math.max(max, floor, 1);
  const span = hi - lo;
  const step = STEPS.find((s) => Math.ceil(hi / s) - Math.floor(lo / s) < maxTicks) ?? STEPS[STEPS.length - 1];
  const start = Math.floor(lo / step) * step;
  const end = Math.ceil(hi / step) * step;
  const ticks: number[] = [];
  for (let v = start; v <= end && ticks.length < 100; v += step) ticks.push(v);
  return span <= 0 ? { domain: [0, step], ticks: [0, step] } : { domain: [start, end], ticks };
}
