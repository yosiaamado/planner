import { Lock } from "lucide-react";
import { MonthStatusBadge } from "@/components/ui/badge";
import { Money } from "@/components/ui/money";
import type { PlanCell, PlanGrid as PlanGridData } from "@/lib/api/plans";
import { JENIS_LABEL } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";
import { cn } from "@/lib/utils";
import type { CellTarget } from "./cell-editor-sheet";

const STICKY = "sticky left-0 z-10 border-r border-border bg-surface";

function plain(n: number) {
  return formatRupiah(n).replace("Rp", "");
}

function Dash() {
  return <span className="text-muted/60" aria-label="Tidak ada data">–</span>;
}

function Cell({ platformId, name, bulan, cell, onEdit }: { platformId: string; name: string; bulan: string; cell?: PlanCell; onEdit: (t: CellTarget) => void }) {
  const label = `${name}, ${formatMonth(bulan)}`;
  if (cell?.locked) {
    return (
      <td className="p-1 text-right">
        <span
          role="img"
          aria-label={`${label}: ${formatRupiah(cell.nominal)}, dikunci oleh pinjaman`}
          title="Dikunci oleh pinjaman"
          className="hatch flex min-h-9 w-full items-center justify-end gap-1.5 rounded-lg bg-surface-2 px-2 tabular-nums text-muted"
        >
          <Lock className="size-3.5 shrink-0" aria-hidden />
          {plain(cell.nominal)}
        </span>
      </td>
    );
  }
  return (
    <td className="p-0 text-right">
      <button
        type="button"
        aria-label={`${label}: ${cell ? formatRupiah(cell.nominal) : "kosong"}. Ubah`}
        onClick={() => onEdit({ platformId, name, bulan, cell })}
        className={cn("min-h-11 w-full px-3 py-2 text-right tabular-nums transition-colors hover:bg-accent-soft", !cell && "text-muted/60")}
      >
        {cell ? plain(cell.nominal) : "–"}
      </button>
    </td>
  );
}

export function PlanGrid({ data, onEdit }: { data: PlanGridData; onEdit: (t: CellTarget) => void }) {
  const cols = data.months.length + 2;
  const summaryByMonth = new Map(data.summary.map((r) => [r.bulan, r]));
  return (
    <div className="overflow-x-auto rounded-3xl border border-border bg-surface shadow-card">
      <table className="w-max min-w-full border-collapse text-sm">
        <caption className="sr-only">Rencana per platform dan bulan, dalam rupiah</caption>
        <thead>
          <tr className="border-b border-border text-xs text-muted">
            <th scope="col" className={cn(STICKY, "w-40 min-w-40 px-3 py-3 text-left font-medium")}>Platform</th>
            {data.months.map((m) => (
              <th key={m} scope="col" className="min-w-28 px-3 py-3 text-right font-medium">
                {monthLabelShort(m)} <span className="block font-normal">{m.slice(0, 4)}</span>
              </th>
            ))}
            <th scope="col" className="min-w-32 px-3 py-3 text-right font-medium">Total</th>
          </tr>
        </thead>
        <tbody>
          {data.groups.map((g) => (
            <GroupRows key={g.jenis} group={g} months={data.months} cols={cols} onEdit={onEdit} />
          ))}
        </tbody>
        <tfoot className="border-t-2 border-border">
          {(["masuk", "keluar", "sisa", "saldo"] as const).map((k) => (
            <tr key={k} className={cn("border-b border-border", (k === "sisa" || k === "saldo") && "font-semibold")}>
              <th scope="row" className={cn(STICKY, "px-3 py-2.5 text-left capitalize")}>{k}</th>
              {data.months.map((m) => {
                const v = summaryByMonth.get(m)?.[k];
                return (
                  <td key={m} className="px-3 py-2.5 text-right">
                    {v == null ? <Dash /> : <Money value={v} />}
                  </td>
                );
              })}
              <td />
            </tr>
          ))}
          <tr>
            <th scope="row" className={cn(STICKY, "px-3 py-2.5 text-left")}>Status</th>
            {data.months.map((m) => {
              const status = summaryByMonth.get(m)?.status;
              return (
                <td key={m} className="px-3 py-2.5 text-right">
                  {status ? <MonthStatusBadge status={status} /> : <Dash />}
                </td>
              );
            })}
            <td />
          </tr>
        </tfoot>
      </table>
    </div>
  );
}

function GroupRows({ group, months, cols, onEdit }: { group: PlanGridData["groups"][number]; months: string[]; cols: number; onEdit: (t: CellTarget) => void }) {
  return (
    <>
      <tr className="bg-surface-2">
        <th scope="colgroup" colSpan={cols} className="sticky left-0 px-3 py-2 text-left text-xs font-semibold uppercase tracking-wider text-muted">
          {JENIS_LABEL[group.jenis]}
        </th>
      </tr>
      {group.platforms.map((p) => (
        <tr key={p.platformId} className="border-b border-border">
          <th scope="row" className={cn(STICKY, "px-3 py-1 text-left font-medium")}>
            <span className="block max-w-36 truncate" title={p.name}>{p.name}</span>
            {!p.isActive ? <span className="text-xs font-normal text-muted">Diarsipkan</span> : null}
          </th>
          {months.map((m) => (
            <Cell key={m} platformId={p.platformId} name={p.name} bulan={m} cell={p.cells[m]} onEdit={onEdit} />
          ))}
          <td className="px-3 py-2 text-right font-medium tabular-nums">{plain(p.total)}</td>
        </tr>
      ))}
    </>
  );
}
