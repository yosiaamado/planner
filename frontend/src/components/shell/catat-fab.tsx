"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { EntrySheet } from "@/components/daily/entry-sheet";
import { TransactionFormSheet } from "@/components/transactions/transaction-form-sheet";
import { useAppMode } from "@/lib/app-mode";

function QuickAddSheet({ open, onOpenChange }: { open: boolean; onOpenChange: (o: boolean) => void }) {
  const daily = useAppMode() === "daily";
  return daily ? <EntrySheet open={open} onOpenChange={onOpenChange} /> : <TransactionFormSheet open={open} onOpenChange={onOpenChange} />;
}

/** Quick-add: floats above the bottom bar on phones and beside it from `md`. Opens the daily quick add in Daily Budget mode. */
export function CatatFab() {
  const [open, setOpen] = useState(false);
  const daily = useAppMode() === "daily";
  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        aria-label={daily ? "Catat pengeluaran" : "Catat transaksi"}
        className="fixed bottom-[calc(6.25rem+env(safe-area-inset-bottom))] right-4 z-30 inline-flex size-14 items-center justify-center rounded-full bg-accent text-accent-fg shadow-[0_10px_30px_-8px_var(--accent)] transition-transform duration-150 hover:scale-105 active:scale-90 md:bottom-[calc(1.125rem+env(safe-area-inset-bottom))] md:left-[calc(50%+15rem)] md:right-auto"
      >
        <Plus className="size-6" aria-hidden />
      </button>
      <QuickAddSheet open={open} onOpenChange={setOpen} />
    </>
  );
}
