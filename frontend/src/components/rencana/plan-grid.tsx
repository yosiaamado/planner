import { CalendarDays, Lock } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Badge, MonthStatusBadge } from "@/components/ui/badge";
import { Money } from "@/components/ui/money";
import type { LivingPeringatan } from "@/lib/api/living-cost";
import { useSetCell, type PlanCell, type PlanGrid as PlanGridData } from "@/lib/api/plans";
import { JENIS_LABEL } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth, monthLabelShort } from "@/lib/month";
import { cn } from "@/lib/utils";
import { BalanceAdjustRow, type BalanceAdjust } from "./balance-adjust-row";
import type { CellTarget } from "./cell-editor-sheet";
import { checkKey, StatusRow, plainRupiah as plain, STICKY_CELL as STICKY, UncheckSheet, usePlanChecks, type CheckTarget, type StatusKind } from "./plan-cell-status";
import { InlineAmountInput } from "./inline-amount-input";
import { MonthWarning } from "./living-warning";
import { SavingsPlanRow } from "./savings-plan-row";
import type { SavingsTarget } from "./savings-plan-sheet";

function Dash() {
  return <span className="text-muted/60" aria-label="Tidak ada data">–</span>;
}

type StatusProps = { status?: CheckTarget; showCheckbox: boolean; busy: boolean; onToggle: (t: CheckTarget) => void };

const AMOUNT_BTN = "flex min-h-11 min-w-0 flex-1 items-center justify-end gap-1.5 px-3 py-2 text-right tabular-nums transition-colors hover:bg-accent-soft";

function CellInlineEditor({ platformId, bulan, initial, label, onDone }: { platformId: string; bulan: string; initial: number | null; label: string; onDone: () => void }) {
  const save = useSetCell();
  return (
    <InlineAmountInput
      initial={initial}
      label={label}
      onCancel={onDone}
      onSave={async (nominal) => {
        await save.mutateAsync({ platformId, bulan, nominal });
        toast.success(nominal === 0 ? "Rencana dikosongkan" : "Rencana tersimpan");
        onDone();
      }}
    />
  );
}

function Cell({ platformId, name, bulan, cell, onEdit, onDaily, st }: { platformId: string; name: string; bulan: string; cell?: PlanCell; onEdit: (t: CellTarget) => void; onDaily?: (t: CellTarget) => void; st: StatusProps }) {
  const [editing, setEditing] = useState(false);
  const label = `${name}, ${formatMonth(bulan)}`;
  const target = { platformId, name, bulan, cell };
  const editable = !onDaily && (!cell || (!cell.locked && cell.loanIds.length === 0));
  const openFull = () => (onDaily ?? onEdit)(target);
  const startEdit = editable ? () => setEditing(true) : openFull;
  // Daily Budget rows are realised through daily entries, so they get no status circle.
  const row = { target: onDaily ? undefined : st.status, showCheck: st.showCheckbox, busy: st.busy, onToggle: st.onToggle };

  if (cell?.locked) {
    const locked = `${label}: ${formatRupiah(cell.nominal)}, dikunci oleh pinjaman`;
    const cls = "hatch m-1 flex min-h-9 min-w-0 flex-1 items-center justify-end gap-1.5 rounded-lg bg-surface-2 px-2 tabular-nums text-muted";
    const body = (
      <>
        <Lock className="size-3.5 shrink-0" aria-hidden />
        {plain(cell.nominal)}
      </>
    );
    return (
      <td className="p-0 text-right align-top">
        <StatusRow {...row}>
          {(api) =>
            api.touch && st.status ? (
              <button type="button" aria-label={locked} aria-describedby={api.describedBy} onClick={api.open} className={cls}>
                {body}
              </button>
            ) : (
              <span role="img" aria-label={locked} title="Dikunci oleh pinjaman" className={cls}>
                {body}
              </span>
            )
          }
        </StatusRow>
      </td>
    );
  }

  if (editing) {
    return (
      <td className="p-0 text-right align-top">
        <StatusRow {...row} plain>
          {() => <CellInlineEditor platformId={platformId} bulan={bulan} initial={cell && cell.manualNominal > 0 ? cell.manualNominal : null} label={`Rencana ${label}`} onDone={() => setEditing(false)} />}
        </StatusRow>
      </td>
    );
  }

  return (
    <td className="p-0 text-right align-top">
      <StatusRow {...row} editLabel={onDaily ? "Lihat catatan harian" : "Ubah"} onEdit={startEdit}>
        {(api) => (
          <button
            type="button"
            aria-label={`${label}: ${cell ? formatRupiah(cell.nominal) : "kosong"}. ${onDaily ? "Lihat catatan harian" : "Ubah"}`}
            aria-describedby={api.describedBy}
            onClick={api.touch && st.status ? api.open : startEdit}
            className={cn(AMOUNT_BTN, !cell && "text-muted/60")}
          >
            {onDaily ? <CalendarDays className="size-3.5 shrink-0 text-accent-text" aria-hidden /> : null}
            {cell ? plain(cell.nominal) : "–"}
          </button>
        )}
      </StatusRow>
    </td>
  );
}

const KIND: Record<string, StatusKind> = { pemasukan: "pemasukan", pemasukan_tambahan: "pemasukan" };

type FooterKey = "realisasiSisa" | "selisih" | "mutasiTabungan" | "tabungan" | "joinPlan" | "totalAset";

const FOOTER: { key: FooterKey; label: string; strong?: boolean; signed?: boolean }[] = [
  { key: "realisasiSisa", label: "Realisasi" },
  { key: "selisih", label: "Selisih", signed: true },
  { key: "mutasiTabungan", label: "Ke tabungan" },
  { key: "tabungan", label: "Tabungan" },
  { key: "joinPlan", label: "Join Plan" },
  { key: "totalAset", label: "Total aset", strong: true },
];

export function PlanGrid({ data, warnings, onEdit, onOpenDaily, onEditSavings, adjust }: { data: PlanGridData; warnings?: ReadonlyMap<string, LivingPeringatan>; onEdit: (t: CellTarget) => void; onOpenDaily?: (t: CellTarget) => void; onEditSavings?: (t: SavingsTarget) => void; adjust?: BalanceAdjust }) {
  const cols = data.months.length + 2;
  const summaryByMonth = new Map(data.summary.map((r) => [r.bulan, r]));
  const checks = usePlanChecks();
  const showJoinPlan = data.summary.some((r) => !!r.joinPlan);
  const footerValue = (m: string, k: FooterKey): number | null => {
    const row = summaryByMonth.get(m);
    if (!row || row.masuk == null) return null;
    if (k === "selisih") return row.realisasiSisa == null ? null : (row.selisihRealisasiRencana?.sisa ?? null);
    return row[k] ?? null;
  };
  return (
    <div className="space-y-3">
      {checks.error ? (
        <div role="alert" className="flex items-start justify-between gap-3 rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          <span>{checks.error}</span>
          <button type="button" onClick={checks.clearError} className="-my-1 min-h-8 shrink-0 rounded px-2 text-xs font-semibold underline">
            Tutup
          </button>
        </div>
      ) : null}
      <div className="overflow-x-auto rounded-3xl border border-border bg-surface shadow-card">
      <table className="w-max min-w-full border-collapse text-sm">
        <caption className="sr-only">Rencana per platform dan bulan, dalam rupiah</caption>
        <thead>
          <tr className="border-b border-border text-xs text-muted">
            <th scope="col" className={cn(STICKY, "w-40 min-w-40 px-3 py-3 text-left font-medium")}>Platform</th>
            {data.months.map((m) => (
              <th key={m} scope="col" className="w-38 min-w-38 px-3 py-3 text-right align-bottom font-medium">
                {warnings?.get(m) ? <MonthWarning warning={warnings.get(m)!} /> : null}
                {monthLabelShort(m)} <span className="block font-normal">{m.slice(0, 4)}</span>
              </th>
            ))}
            <th scope="col" className="min-w-32 px-3 py-3 text-right font-medium">Total</th>
          </tr>
        </thead>
        <tbody>
          {adjust ? <BalanceAdjustRow data={data} adjust={adjust} /> : null}
          {data.groups.map((g) => (
            <GroupRows key={g.jenis} group={g} months={data.months} cols={cols} busyKeys={checks.busyKeys} onEdit={onEdit} onOpenDaily={onOpenDaily} onToggle={(t) => void checks.toggle(t)} />
          ))}
          {data.tabungan && onEditSavings ? <SavingsPlanRow data={data} busyKeys={checks.busyKeys} onEdit={onEditSavings} onToggle={(t) => void checks.toggle(t)} /> : null}
        </tbody>
        <tfoot className="border-t-2 border-border">
          {(["masuk", "keluar", "sisa", "saldo"] as const).map((k) => (
            <tr key={k} className={cn("border-b border-border", (k === "sisa" || k === "saldo") && "font-semibold")}>
              <th scope="row" className={cn(STICKY, "px-3 py-2.5 text-left")}>{k === "saldo" ? "Saldo utama" : k[0].toUpperCase() + k.slice(1)}</th>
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
          {FOOTER.filter((f) => f.key !== "joinPlan" || showJoinPlan).map((f) => (
            <tr key={f.key} className={cn("border-b border-border", f.strong && "font-semibold")}>
              <th scope="row" className={cn(STICKY, "px-3 py-2.5 text-left")}>{f.label}</th>
              {data.months.map((m) => {
                const v = footerValue(m, f.key);
                return (
                  <td key={m} className="px-3 py-2.5 text-right">
                    {v == null ? <Dash /> : <Money value={v} signed={f.signed} />}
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
      <UncheckSheet target={checks.confirm} onClose={checks.closeConfirm} onConfirm={checks.confirmUncheck} />
    </div>
  );
}

function GroupRows({ group, months, cols, busyKeys, onEdit, onOpenDaily, onToggle }: { group: PlanGridData["groups"][number]; months: string[]; cols: number; busyKeys: ReadonlySet<string>; onEdit: (t: CellTarget) => void; onOpenDaily?: (t: CellTarget) => void; onToggle: (t: CheckTarget) => void }) {
  const kind = KIND[group.jenis] ?? "pengeluaran";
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
            {p.dailyLink ? (
              <Badge tone="accent" className="mt-0.5 block w-fit">
                Daily Budget
              </Badge>
            ) : null}
          </th>
          {months.map((m) => {
            const status = p.status?.[m];
            const st: StatusProps = {
              status: status ? { platformId: p.platformId, name: p.name, bulan: m, kind, status } : undefined,
              showCheckbox: !p.dailyLink,
              busy: busyKeys.has(checkKey(p.platformId, m)),
              onToggle,
            };
            return <Cell key={m} platformId={p.platformId} name={p.name} bulan={m} cell={p.cells[m]} onEdit={onEdit} onDaily={p.dailyLink ? onOpenDaily : undefined} st={st} />;
          })}
          <td className="px-3 py-2 text-right align-top font-medium tabular-nums">{plain(p.total)}</td>
        </tr>
      ))}
    </>
  );
}
