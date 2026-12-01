"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { EntrySheet } from "@/components/daily/entry-sheet";
import { TransactionFormSheet } from "@/components/transactions/transaction-form-sheet";
import { Button } from "@/components/ui/button";
import { useAppMode } from "@/lib/app-mode";

function QuickAddSheet({ open, onOpenChange }: { open: boolean; onOpenChange: (o: boolean) => void }) {
  const daily = useAppMode() === "daily";
  return daily ? <EntrySheet open={open} onOpenChange={onOpenChange} /> : <TransactionFormSheet open={open} onOpenChange={onOpenChange} />;
}

/** Mobile quick-add: floats above the bottom bar. Opens the daily quick add in Daily Budget mode. */
export function CatatFab() {
  const [open, setOpen] = useState(false);
  const daily = useAppMode() === "daily";
  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        aria-label={daily ? "Catat pengeluaran" : "Catat transaksi"}
        className="fixed bottom-[calc(6.25rem+env(safe-area-inset-bottom))] right-4 z-30 inline-flex size-14 items-center justify-center rounded-full bg-accent text-accent-fg shadow-[0_10px_30px_-8px_var(--accent)] transition-transform duration-150 hover:scale-105 active:scale-90 lg:hidden"
      >
        <Plus className="size-6" aria-hidden />
      </button>
      <QuickAddSheet open={open} onOpenChange={setOpen} />
    </>
  );
}

/** Desktop quick-add in the top bar. */
export function CatatButton() {
  const [open, setOpen] = useState(false);
  const daily = useAppMode() === "daily";
  return (
    <>
      <Button onClick={() => setOpen(true)} className="hidden rounded-full lg:inline-flex" aria-label={daily ? "Catat pengeluaran" : "Catat transaksi"}>
        <Plus className="size-4" aria-hidden />
        Catat
      </Button>
      <QuickAddSheet open={open} onOpenChange={setOpen} />
    </>
  );
}
