"use client";

import { useState } from "react";
import { toast } from "sonner";
import { useSetSavingsPlan, type PlanCellStatus, type PlanGrid } from "@/lib/api/plans";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import { cn } from "@/lib/utils";
import { InlineAmountInput } from "./inline-amount-input";
import { checkKey, plainRupiah, STICKY_CELL, StatusRow, type CheckTarget } from "./plan-cell-status";
import type { SavingsTarget } from "./savings-plan-sheet";

function SavingsInlineEditor({ bulan, initial, onDone }: { bulan: string; initial: number | null; onDone: () => void }) {
  const save = useSetSavingsPlan();
  return (
    <InlineAmountInput
      initial={initial}
      label={`Rencana Tabungan, ${formatMonth(bulan)}`}
      onCancel={onDone}
      onSave={async (nominal) => {
        await save.mutateAsync({ bulan, nominal });
        toast.success(nominal === 0 ? "Rencana tabungan dikosongkan" : "Rencana tabungan tersimpan");
        onDone();
      }}
    />
  );
}

function SavingsCell({ bulan, nominal, status, busy, onToggle }: { bulan: string; nominal: number; status?: PlanCellStatus; busy: boolean; onToggle: (t: CheckTarget) => void }) {
  const [editing, setEditing] = useState(false);
  const edit = () => setEditing(true);
  const target = status ? ({ platformId: null, name: "Tabungan", bulan, kind: "tabungan", status } as const) : undefined;
  const common = { target, showCheck: true, busy, onToggle };
  return (
    <td className="p-0 text-right align-top">
      {editing ? (
        <StatusRow {...common} plain>
          {() => <SavingsInlineEditor bulan={bulan} initial={nominal > 0 ? nominal : null} onDone={() => setEditing(false)} />}
        </StatusRow>
      ) : (
        <StatusRow {...common} onEdit={edit}>
          {(api) => (
            <button
              type="button"
              aria-label={`Tabungan, ${formatMonth(bulan)}: ${nominal > 0 ? formatRupiah(nominal) : "kosong"}. Ubah`}
              aria-describedby={api.describedBy}
              onClick={api.touch && status ? api.open : edit}
              className={cn("flex min-h-11 min-w-0 flex-1 items-center justify-end px-3 py-2 text-right tabular-nums transition-colors hover:bg-accent-soft", nominal === 0 && "text-muted/60")}
            >
              {nominal > 0 ? plainRupiah(nominal) : "–"}
            </button>
          )}
        </StatusRow>
      )}
    </td>
  );
}

// `onEdit` opens the sheet for "Isi beberapa bulan" only; single cells edit inline, each with its own state so one save never closes another editor.
export function SavingsPlanRow({ data, busyKeys, onEdit, onToggle }: { data: PlanGrid; busyKeys: ReadonlySet<string>; onEdit: (t: SavingsTarget) => void; onToggle: (t: CheckTarget) => void }) {
  const { tabungan, months } = data;
  return (
    <tr className="border-b border-t-2 border-border">
      <th scope="row" className={cn(STICKY_CELL, "px-3 py-1 text-left font-medium")}>
        <span className="block">Tabungan</span>
        <span className="text-xs font-normal text-muted">Rencana setor</span>
        <button
          type="button"
          onClick={() => onEdit({ bulan: months[0], nominal: 0, fill: true })}
          className="mt-0.5 block min-h-6 text-xs font-medium text-accent-text underline-offset-2 hover:underline"
        >
          Isi beberapa bulan
        </button>
      </th>
      {months.map((m) => (
        <SavingsCell key={m} bulan={m} nominal={tabungan.cells[m]?.nominal ?? 0} status={tabungan.status[m]} busy={busyKeys.has(checkKey(null, m))} onToggle={onToggle} />
      ))}
      <td className="px-3 py-2 text-right align-top font-medium tabular-nums">{plainRupiah(tabungan.total)}</td>
    </tr>
  );
}
