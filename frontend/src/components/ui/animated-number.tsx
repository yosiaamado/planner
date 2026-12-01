"use client";

import { useEffect, useRef, useState } from "react";
import { useReducedMotion } from "./chart-kit/use-reduced-motion";

function easeOut(p: number) {
  return 1 - Math.pow(1 - p, 3);
}

// "Rp" is set small so the eye reads the magnitude of the figure first.
export function CurrencyText({ text }: { text: string }) {
  const m = /^(-?)Rp(.*)$/.exec(text);
  if (!m) return <>{text}</>;
  return (
    <>
      {m[1]}
      <span className="mr-0.5 align-[0.3em] text-[0.45em] font-medium tracking-normal text-muted">Rp</span>
      {m[2]}
    </>
  );
}

/** Counts up from 0 on first mount and tweens from the previous value afterwards. */
export function AnimatedNumber({ value, format }: { value: number; format: (n: number) => string }) {
  const reduced = useReducedMotion();
  const [shown, setShown] = useState(reduced ? value : 0);
  const shownRef = useRef(shown);
  const first = useRef(true);

  useEffect(() => {
    if (reduced) return;
    const from = first.current ? 0 : shownRef.current;
    const duration = first.current ? 900 : 400;
    first.current = false;
    const start = performance.now();
    let raf = requestAnimationFrame(function tick(now) {
      const p = Math.min(1, (now - start) / duration);
      shownRef.current = from + (value - from) * easeOut(p);
      setShown(shownRef.current);
      if (p < 1) raf = requestAnimationFrame(tick);
    });
    return () => cancelAnimationFrame(raf);
  }, [value, reduced]);

  const final = format(value);
  if (reduced || shown === value) return <CurrencyText text={final} />;
  return (
    <>
      <span className="sr-only">{final}</span>
      <span aria-hidden>
        <CurrencyText text={format(Math.round(shown))} />
      </span>
    </>
  );
}
