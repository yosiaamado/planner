"use client";

import { Check, Clipboard, Download, Sparkles } from "lucide-react";
import { useState, useSyncExternalStore } from "react";
import { toast } from "sonner";
import { Card } from "@/components/ui/card";
import { describeError } from "@/lib/api/errors";
import { aiMarkdownUrl, fetchAiMarkdown } from "@/lib/api/daily-reports";
import { cn } from "@/lib/utils";

function subscribe(cb: () => void) {
  window.addEventListener("online", cb);
  window.addEventListener("offline", cb);
  return () => {
    window.removeEventListener("online", cb);
    window.removeEventListener("offline", cb);
  };
}

async function copyMarkdown(): Promise<void> {
  // Safari drops the user gesture across an await, so hand it a promise instead of the resolved text.
  if (typeof ClipboardItem !== "undefined" && navigator.clipboard?.write) {
    const blob = fetchAiMarkdown().then((t) => new Blob([t], { type: "text/plain" }));
    await navigator.clipboard.write([new ClipboardItem({ "text/plain": blob })]);
    return;
  }
  if (!navigator.clipboard?.writeText) throw new Error("clipboard-unavailable");
  await navigator.clipboard.writeText(await fetchAiMarkdown());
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

  async function onCopy() {
    setState("copying");
    try {
      await copyMarkdown();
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
        Satu berkas ringkas berisi pengaturan, rencana setahun ke depan, pinjaman, tagihan, transaksi 3 bulan terakhir, dan Daily Budget. Tempel ke asisten AI untuk bertanya soal keuangan Anda. Tanpa email, nama akun, atau ID. Nama pinjaman, platform dan catatan ikut tersalin.
      </p>
      <div className="mt-5 flex flex-col gap-3 sm:flex-row">
        <a
          href={online ? aiMarkdownUrl() : undefined}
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
