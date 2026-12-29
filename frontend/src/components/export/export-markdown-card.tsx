"use client";

import { Check, Clipboard, Download, Sparkles } from "lucide-react";
import { useState, useSyncExternalStore } from "react";
import { toast } from "sonner";
import { Card } from "@/components/ui/card";
import { MonthRangePicker, type MonthRange, type MonthRangePreset } from "@/components/ui/month-range-picker";
import { describeError } from "@/lib/api/errors";
import { aiMarkdownUrl, fetchAiMarkdown, type AiMarkdownParams } from "@/lib/api/daily-reports";
import type { Month } from "@/lib/api/types";
import { addMonths } from "@/lib/month";
import { useCurrentMonth } from "@/lib/use-current-month";
import { cn } from "@/lib/utils";

// Same limits as GET /api/export/ai-context.md.
export const MAX_PLAN_MONTHS = 36;
export const MAX_TX_MONTHS = 24;

const PLAN_PRESETS: MonthRangePreset[] = [
  { label: "6 bulan", months: 6 },
  { label: "12 bulan", months: 12 },
  { label: "24 bulan", months: 24 },
];

export function defaultMarkdownRanges(current: Month): { plan: MonthRange; tx: MonthRange } {
  return {
    plan: { from: current, to: addMonths(current, 11) },
    tx: { from: addMonths(current, -2), to: current },
  };
}

function subscribe(cb: () => void) {
  window.addEventListener("online", cb);
  window.addEventListener("offline", cb);
  return () => {
    window.removeEventListener("online", cb);
    window.removeEventListener("offline", cb);
  };
}

async function copyMarkdown(params: AiMarkdownParams): Promise<void> {
  // Safari drops the user gesture across an await, so hand it a promise instead of the resolved text.
  if (typeof ClipboardItem !== "undefined" && navigator.clipboard?.write) {
    const blob = fetchAiMarkdown(params).then((t) => new Blob([t], { type: "text/plain" }));
    await navigator.clipboard.write([new ClipboardItem({ "text/plain": blob })]);
    return;
  }
  if (!navigator.clipboard?.writeText) throw new Error("clipboard-unavailable");
  await navigator.clipboard.writeText(await fetchAiMarkdown(params));
}

const BUTTON =
  "inline-flex min-h-11 w-full items-center justify-center gap-2 rounded-xl px-4 text-sm font-semibold transition-[background-color,filter,transform] duration-150 active:scale-[0.97] sm:w-auto";

export function ExportMarkdownCard() {
  const online = useSyncExternalStore(
    subscribe,
    () => navigator.onLine,
    () => true,
  );
  const [state, setState] = useState<"idle" | "copying" | "copied">("idle");
  const { month: current } = useCurrentMonth();
  const defaults = defaultMarkdownRanges(current);
  const [pickedPlan, setPlan] = useState<MonthRange | null>(null);
  const [pickedTx, setTx] = useState<MonthRange | null>(null);
  const plan = pickedPlan ?? defaults.plan;
  const tx = pickedTx ?? defaults.tx;
  const params: AiMarkdownParams = { from: plan.from, to: plan.to, txFrom: tx.from, txTo: tx.to };

  async function onCopy() {
    setState("copying");
    try {
      await copyMarkdown(params);
      toast.success("Disalin");
      setState("copied");
      window.setTimeout(() => setState("idle"), 2000);
    } catch (e) {
      setState("idle");
      toast.error(e instanceof Error && e.message === "clipboard-unavailable" ? "Browser ini tidak mengizinkan menyalin. Unduh berkasnya saja." : `Gagal menyalin. ${describeError(e)}`);
    }
  }

  return (
    <Card aria-labelledby="md-title" index={3} className="flex flex-col">
      <span className="flex size-11 items-center justify-center rounded-2xl bg-accent-soft text-accent-text">
        <Sparkles className="size-5" aria-hidden />
      </span>
      <h2 id="md-title" className="mt-4 text-base font-semibold tracking-tight">
        Konteks untuk AI (Markdown)
      </h2>
      <p className="mt-1 max-w-2xl text-sm text-muted">
        Satu berkas ringkas berisi pengaturan, rencana, pinjaman, tagihan, transaksi, dan Daily Budget. Tempel ke asisten AI untuk bertanya soal keuangan Anda. Tanpa email, nama akun, atau ID. Nama pinjaman, platform dan catatan ikut tersalin.
      </p>
      <div className="mt-5 grid gap-4 sm:grid-cols-2 sm:max-w-2xl">
        <div className="flex min-w-0 flex-col gap-1.5">
          <label htmlFor="md-plan" className="text-xs font-medium text-muted">
            Rentang rencana (maks. {MAX_PLAN_MONTHS} bulan)
          </label>
          <MonthRangePicker
            id="md-plan"
            aria-label="Rentang rencana"
            title="Rentang rencana"
            className="w-full tabular-nums"
            value={plan}
            current={current}
            onValueChange={setPlan}
            maxSpan={MAX_PLAN_MONTHS}
            presets={PLAN_PRESETS}
          />
        </div>
        <div className="flex min-w-0 flex-col gap-1.5">
          <label htmlFor="md-tx" className="text-xs font-medium text-muted">
            Rentang transaksi (maks. {MAX_TX_MONTHS} bulan)
          </label>
          <MonthRangePicker
            id="md-tx"
            aria-label="Rentang transaksi"
            title="Rentang transaksi"
            className="w-full tabular-nums"
            value={tx}
            current={current}
            onValueChange={setTx}
            maxSpan={MAX_TX_MONTHS}
          />
        </div>
      </div>
      <div className="mt-5 flex flex-col gap-3 sm:flex-row">
        <a
          href={online ? aiMarkdownUrl(params) : undefined}
          download
          aria-disabled={!online}
          className={cn(BUTTON, "bg-accent text-accent-fg shadow-[0_6px_20px_-8px_var(--accent)] hover:brightness-110", !online && "pointer-events-none opacity-50")}
        >
          <Download className="size-4" aria-hidden />
          Unduh Markdown untuk AI
        </a>
        <button
          type="button"
          onClick={() => void onCopy()}
          disabled={!online || state === "copying"}
          className={cn(BUTTON, "border border-border-strong bg-surface-2 text-text hover:bg-surface-3 disabled:pointer-events-none disabled:opacity-50")}
        >
          {state === "copied" ? <Check className="size-4" aria-hidden /> : <Clipboard className="size-4" aria-hidden />}
          {state === "copying" ? "Menyalin…" : state === "copied" ? "Tersalin" : "Salin ke clipboard"}
        </button>
      </div>
    </Card>
  );
}
