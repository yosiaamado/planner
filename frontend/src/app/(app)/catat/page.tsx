import type { Metadata } from "next";
import { Suspense } from "react";
import { TransactionList } from "@/components/transactions/transaction-list";

export const metadata: Metadata = { title: "Catat" };

export default function CatatPage() {
  return (
    <Suspense fallback={null}>
      <TransactionList />
    </Suspense>
  );
}
