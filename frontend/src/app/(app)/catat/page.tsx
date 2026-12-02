import type { Metadata } from "next";
import { Suspense } from "react";
import { BalanceAdjustmentHistory } from "@/components/balance/balance-adjustment-history";
import { TransactionList } from "@/components/transactions/transaction-list";

export const metadata: Metadata = { title: "Catat" };

export default function CatatPage() {
  return (
    <div className="space-y-4">
      <Suspense fallback={null}>
        <TransactionList />
      </Suspense>
      <BalanceAdjustmentHistory />
    </div>
  );
}
