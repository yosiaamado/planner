import { Money } from "@/components/ui/money";
import type { PlanGrid } from "@/lib/api/plans";
import { formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";
import { STICKY_CELL } from "./plan-cell-status";

/** `month` is the budget month a new adjustment lands in; `onOpen` opens the shared "Sesuaikan saldo" sheet. */
export type BalanceAdjust = { month: string | null; onOpen: () => void };

export function BalanceAdjustRow({ data, adjust }: { data: PlanGrid; adjust: BalanceAdjust }) {
  const byMonth = new Map(data.summary.map((r) => [r.bulan, r.penyesuaian ?? 0]));
  return (
    <tr className="border-b border-border">
      <th scope="row" className={cn(STICKY_CELL, "px-3 py-1 text-left font-medium")}>
        <span className="block">Penyesuaian saldo</span>
        <span className="block text-xs font-normal text-muted">Ikuti saldo nyata</span>
        <button type="button" onClick={adjust.onOpen} className="mt-0.5 block min-h-6 text-xs font-medium text-accent-text underline-offset-2 hover:underline">
          Sesuaikan saldo
        </button>
      </th>
      {data.months.map((m) => {
        const v = byMonth.get(m) ?? 0;
        const value = v !== 0 ? <Money value={v} signed /> : null;
        return (
          <td key={m} className="p-0 text-right align-top">
            {m === adjust.month ? (
              <button
                type="button"
                onClick={adjust.onOpen}
                aria-label={`Sesuaikan saldo ${formatMonth(m)}`}
                className="flex min-h-11 w-full items-center justify-end px-3 py-2 text-right tabular-nums transition-colors hover:bg-accent-soft"
              >
                {value ?? <span className="font-medium text-accent-text">Sesuaikan</span>}
              </button>
            ) : (
              <span className="flex min-h-11 items-center justify-end px-3 py-2">{value ?? <span className="text-muted/60" aria-label="Tidak ada penyesuaian">–</span>}</span>
            )}
          </td>
        );
      })}
      <td />
    </tr>
  );
}
