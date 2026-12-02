"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { RoundCheck, type RoundCheckTone } from "@/components/ui/round-check";
import { Sheet } from "@/components/ui/sheet";
import { StatusPopover, type StatusPopoverApi } from "@/components/ui/status-popover";
import { describeError } from "@/lib/api/errors";
import { invalidateMoney } from "@/lib/api/query-keys";
import { useCheckPlan, useCheckSavingsPlan, useUncheckPlan, useUncheckSavingsPlan, type PlanCellStatus } from "@/lib/api/plans";
import type { RencanaStatus } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";

export const STICKY_CELL = "sticky left-0 z-10 border-r border-border bg-surface";

export function plainRupiah(n: number) {
  return formatRupiah(n).replace("Rp", "");
}

export type StatusKind = "pengeluaran" | "pemasukan" | "tabungan";

const LUNAS_LABEL: Record<StatusKind, string> = { pengeluaran: "Lunas", pemasukan: "Diterima", tabungan: "Disetor" };
const TONE: Record<RencanaStatus, RoundCheckTone> = { belum: "belum", sebagian: "sebagian", lunas: "penuh", lebih: "penuh", tanpa_rencana: "belum" };

export function statusLabel(status: RencanaStatus, kind: StatusKind): string {
  if (status === "lunas") return LUNAS_LABEL[kind];
  if (status === "belum") return "Belum";
  if (status === "sebagian") return "Sebagian";
  if (status === "lebih") return "Lebih";
  return "Tanpa rencana";
}

export type CheckTarget = { platformId: string | null; name: string; bulan: string; kind: StatusKind; status: PlanCellStatus };

export const checkKey = (platformId: string | null, bulan: string) => `${platformId ?? "tabungan"}:${bulan}`;

function PlanStatusCircle({ target, showCheck, busy, onToggle, describedBy }: { target: CheckTarget; showCheck: boolean; busy: boolean; onToggle: (t: CheckTarget) => void; describedBy?: string }) {
  const { status: st, name, bulan, kind } = target;
  const tone = TONE[st.status];
  if (!showCheck) return <RoundCheck checked={st.checked} label={`Status ${name} ${formatMonth(bulan)}: ${statusLabel(st.status, kind)}`} tone={tone} aria-describedby={describedBy} />;
  return <RoundCheck checked={st.checked || st.ditandaiLunas} label={`Centang ${name} ${formatMonth(bulan)}`} tone={tone} disabled={!st.checkable || busy} aria-describedby={describedBy} onCheckedChange={() => onToggle(target)} />;
}

export function StatusInfo({ target }: { target: CheckTarget }) {
  const { status: st, kind } = target;
  const rows: [string, number][] = [["Rencana", st.rencana], ["Realisasi", st.realisasi], ["Sisa", st.sisa]];
  if (st.lebih > 0) rows.push(["Lebih", st.lebih]);
  return (
    <div className="space-y-2">
      <p className="font-semibold">{statusLabel(st.status, kind)}</p>
      <dl className="grid grid-cols-[auto_auto] justify-between gap-x-6 gap-y-1 tabular-nums">
        {rows.map(([k, v]) => (
          <div key={k} className="contents">
            <dt className="text-muted">{k}</dt>
            <dd className="text-right font-medium">{formatRupiah(v)}</dd>
          </div>
        ))}
      </dl>
      {st.ditandaiLunas ? <p className="text-xs text-muted">Sudah ditandai lunas dari Tagihan</p> : null}
    </div>
  );
}

// Without a target (future months) it is just the amount. `plain` skips the tooltip/popover, e.g. while the amount is being edited.
export function StatusRow({
  target,
  showCheck,
  busy,
  onToggle,
  plain,
  editLabel = "Ubah",
  onEdit,
  children,
}: {
  target?: CheckTarget;
  showCheck: boolean;
  busy: boolean;
  onToggle: (t: CheckTarget) => void;
  plain?: boolean;
  editLabel?: string;
  onEdit?: () => void;
  children: (api: StatusPopoverApi) => React.ReactNode;
}) {
  const idle: StatusPopoverApi = { touch: false, open: () => {} };
  if (!target) return <div className="flex items-center justify-end">{children(idle)}</div>;
  const circle = (describedBy?: string) => <PlanStatusCircle target={target} showCheck={showCheck} busy={busy} onToggle={onToggle} describedBy={describedBy} />;
  if (plain) {
    return (
      <div className="flex items-center justify-end">
        {circle()}
        {children(idle)}
      </div>
    );
  }
  return (
    <StatusPopover
      content={<StatusInfo target={target} />}
      actions={
        onEdit
          ? (close) => (
              <Button
                variant="secondary"
                className="w-full"
                onClick={() => {
                  close();
                  onEdit();
                }}
              >
                {editLabel}
              </Button>
            )
          : undefined
      }
    >
      {(api) => (
        <>
          {circle(api.describedBy)}
          {children(api)}
        </>
      )}
    </StatusPopover>
  );
}

export function usePlanChecks() {
  const qc = useQueryClient();
  const check = useCheckPlan();
  const uncheck = useUncheckPlan();
  const checkSavings = useCheckSavingsPlan();
  const uncheckSavings = useUncheckSavingsPlan();
  const [error, setError] = useState<string | null>(null);
  const [busyKeys, setBusyKeys] = useState<ReadonlySet<string>>(new Set());
  const [confirm, setConfirm] = useState<CheckTarget | null>(null);

  async function runUncheck(t: CheckTarget) {
    if (t.platformId) await uncheck.mutateAsync({ platformId: t.platformId, bulan: t.bulan });
    else await uncheckSavings.mutateAsync({ bulan: t.bulan });
  }

  async function toggle(t: CheckTarget) {
    setError(null);
    if (t.status.checked && t.status.check?.autoId) return setConfirm(t);
    const key = checkKey(t.platformId, t.bulan);
    setBusyKeys((s) => new Set(s).add(key));
    try {
      if (!t.status.checked) {
        if (t.platformId) await check.mutateAsync({ platformId: t.platformId, bulan: t.bulan });
        else await checkSavings.mutateAsync({ bulan: t.bulan });
        toast.success("Realisasi dicatat");
      } else {
        await runUncheck(t);
        toast.success("Centang dibatalkan");
      }
    } catch (e) {
      setError(describeError(e));
      void invalidateMoney(qc);
    } finally {
      setBusyKeys((s) => {
        const next = new Set(s);
        next.delete(key);
        return next;
      });
    }
  }

  async function confirmUncheck(): Promise<string | null> {
    if (!confirm) return null;
    try {
      await runUncheck(confirm);
      toast.success("Centang dibatalkan");
      setConfirm(null);
      return null;
    } catch (e) {
      void invalidateMoney(qc);
      return describeError(e);
    }
  }

  return { toggle, busyKeys, error, clearError: () => setError(null), confirm, closeConfirm: () => setConfirm(null), confirmUncheck };
}

export function UncheckSheet({ target, onClose, onConfirm }: { target: CheckTarget | null; onClose: () => void; onConfirm: () => Promise<string | null> }) {
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [shown, setShown] = useState(target);
  if (target && target !== shown) setShown(target);
  const nominal = shown?.status.check?.autoNominal ?? 0;
  const body = shown?.kind === "tabungan" ? `Setoran otomatis ${formatRupiah(nominal)} juga akan dihapus.` : `Transaksi otomatis ${formatRupiah(nominal)} juga akan dihapus.`;

  function close() {
    setError(null);
    onClose();
  }

  async function submit() {
    setPending(true);
    setError(null);
    const msg = await onConfirm();
    setPending(false);
    if (msg) setError(msg);
  }

  return (
    <Sheet open={target !== null} onOpenChange={(o) => !o && close()} title="Batalkan centang?" description={shown ? `${shown.name} · ${formatMonth(shown.bulan)}` : undefined}>
      <div className="space-y-4">
        <p className="text-sm text-muted">{body}</p>
        {error ? (
          <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
            {error}
          </div>
        ) : null}
        <div className="flex gap-3">
          <Button variant="secondary" className="flex-1" onClick={close}>
            Kembali
          </Button>
          <Button variant="danger" className="flex-1" disabled={pending} onClick={() => void submit()}>
            {pending ? "Membatalkan…" : "Batalkan centang"}
          </Button>
        </div>
      </div>
    </Sheet>
  );
}
