"use client";

import { useEffect, useId, useRef, useState } from "react";
import { describePlanError } from "@/lib/api/plans";
import { formatNominalInput, maskNominal, parseNominal } from "@/lib/nominal-input";
import { cn } from "@/lib/utils";

const MAX = 1_000_000_000_000;

// Digits and thousand dots are masked as the user types; anything else (a minus, a decimal comma) is kept so save can reject it visibly.
function parse(text: string): { value: number } | { error: string } {
  const t = text.trim();
  if (t === "") return { value: 0 };
  if (!/^\d[\d.]*$/.test(t)) return { error: "Nominal tidak valid" };
  const n = parseNominal(t);
  if (n === null) return { error: "Nominal tidak valid" };
  if (n > MAX) return { error: "Nominal terlalu besar" };
  return { value: n };
}

export function InlineAmountInput({ initial, label, onSave, onCancel }: { initial: number | null; label: string; onSave: (nominal: number) => Promise<void>; onCancel: () => void }) {
  const [text, setText] = useState(formatNominalInput(initial));
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const ref = useRef<HTMLInputElement>(null);
  // Esc, Enter and the blur they cause must not each act on the same edit.
  const settled = useRef(false);
  const errorId = useId();

  useEffect(() => {
    ref.current?.focus();
    ref.current?.select();
  }, []);

  async function commit() {
    if (settled.current) return;
    const r = parse(text);
    if ("error" in r) return setError(r.error);
    if (r.value === (initial ?? 0)) {
      settled.current = true;
      return onCancel();
    }
    settled.current = true;
    setSaving(true);
    setError(null);
    try {
      await onSave(r.value);
    } catch (e) {
      settled.current = false;
      setSaving(false);
      setError(describePlanError(e));
      // Taking focus back would blur (and so close) an editor the user has since opened elsewhere.
      if (document.activeElement === document.body) ref.current?.focus();
    }
  }

  return (
    <div className="min-w-0 flex-1 px-1 py-1">
      <input
        ref={ref}
        type="text"
        inputMode="numeric"
        autoComplete="off"
        aria-label={label}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? errorId : undefined}
        aria-busy={saving || undefined}
        readOnly={saving}
        value={text}
        placeholder="0"
        onChange={(e) => {
          setError(null);
          setText(/[^\d.\s]/.test(e.target.value) ? e.target.value : maskNominal(e.target.value));
        }}
        onKeyDown={(e) => {
          if (e.key === "Enter") {
            e.preventDefault();
            void commit();
          } else if (e.key === "Escape") {
            e.preventDefault();
            e.stopPropagation();
            settled.current = true;
            onCancel();
          }
        }}
        onBlur={() => void commit()}
        className={cn(
          "min-h-9 w-full min-w-24 rounded-lg border bg-surface-2 px-2 text-right text-sm tabular-nums outline-none transition-colors focus:border-accent focus:ring-2 focus:ring-accent/30 read-only:opacity-60",
          error ? "border-danger" : "border-border-strong",
        )}
      />
      {error ? (
        <p id={errorId} role="alert" className="mt-1 text-right text-xs font-medium text-danger">
          {error}
        </p>
      ) : null}
    </div>
  );
}
