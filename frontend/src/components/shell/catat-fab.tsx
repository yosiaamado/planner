"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { TransactionFormSheet } from "@/components/transactions/transaction-form-sheet";

export function CatatFab() {
  const [open, setOpen] = useState(false);
  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        aria-label="Catat transaksi"
        className="fixed bottom-[calc(5rem+env(safe-area-inset-bottom))] right-4 z-30 inline-flex size-14 items-center justify-center rounded-full bg-accent text-accent-fg shadow-lg transition-transform duration-150 hover:scale-105 active:scale-95 lg:bottom-8 lg:right-8"
      >
        <Plus className="size-6" aria-hidden />
      </button>
      <TransactionFormSheet open={open} onOpenChange={setOpen} />
    </>
  );
}
