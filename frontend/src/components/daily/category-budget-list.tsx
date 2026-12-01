"use client";

import { CopyPlus, TriangleAlert } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { MoneyField } from "@/components/ui/money-field";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import { useCopyDailyBudgets, useDailyCategories, useDailyOverview, usePutDailyBudgets, type DailyCategorySpend } from "@/lib/api/daily";
import { describeError } from "@/lib/api/errors";
import type { Month } from "@/lib/api/types";
import { formatMonth, formatRupiah } from "@/lib/format";
import { addMonths } from "@/lib/month";
import { formatNominalInput, parseNominal } from "@/lib/nominal-input";
import { cn } from "@/lib/utils";
import { CategoryIcon } from "./category-icon";

const FILL = { aman: "bg-accent", hampir: "bg-warning", over: "bg-danger", tanpa_budget: "bg-transparent" } as const;

function statusText(r: DailyCategorySpend): string {
  if (r.budget === null) return "Belum ada budget";
  if (r.status === "over") return `Melebihi ${formatRupiah(r.spent - r.budget)}`;
  if (r.status === "hampir") return `Hampir habis, sisa ${formatRupiah(r.budget - r.spent)}`;
  return `Sisa ${formatRupiah(r.budget - r.spent)}`;
}

export function CategoryBudgetList({ bulan }: { bulan: Month }) {
  const overview = useDailyOverview(bulan);
  const categories = useDailyCategories("expense");
  const copy = useCopyDailyBudgets();
  const [editing, setEditing] = useState<DailyCategorySpend | null>(null);

  const o = overview.data;
  const active = categories.data ?? [];
  const spendOf = new Map((o?.perCategory ?? []).map((r) => [r.categoryId, r]));
  const rows: (DailyCategorySpend & { editable: boolean })[] = [
    ...active.map((c) => ({ ...(spendOf.get(c.id) ?? { categoryId: c.id, name: c.name, icon: c.icon, warna: c.warna, spent: 0, budget: null, sisa: null, status: "tanpa_budget" as const }), editable: true })),
    ...(o?.perCategory ?? []).filter((r) => !active.some((c) => c.id === r.categoryId)).map((r) => ({ ...r, editable: false })),
  ];
  const overTotal = o ? o.categoryBudgetTotal > o.budget && o.categoryBudgetTotal > 0 : false;

  function copyFromPrevious() {
    copy.mutate(
      { sourceMonth: addMonths(bulan, -1), targetMonth: bulan, overwrite: false },
      {
        onSuccess: (r) => toast.success(r.copied === 0 ? "Tidak ada budget baru untuk disalin" : `${r.copied} budget disalin${r.skipped ? `, ${r.skipped} dilewati` : ""}`),
        onError: (e) => toast.error(describeError(e)),
      },
    );
  }

  return (
    <Card aria-labelledby="cat-budget-title">
      <CardHeader
        title="Budget per kategori"
        titleId="cat-budget-title"
        eyebrow={formatMonth(bulan)}
        action={
          <Button variant="secondary" className="px-3" onClick={copyFromPrevious} disabled={copy.isPending}>
            <CopyPlus className="size-4" aria-hidden />
            Salin bulan lalu
          </Button>
        }
      />
      {overview.isPending || categories.isPending ? (
        <div aria-busy className="space-y-3">
          {[0, 1, 2, 3].map((i) => (
            <Skeleton key={i} className="h-16" />
          ))}
        </div>
      ) : overview.isError || categories.isError ? (
        <StatePanel kind="error" title="Budget kategori belum bisa dimuat" description={describeError(overview.error ?? categories.error)}>
          <Button
            onClick={() => {
              void overview.refetch();
              void categories.refetch();
            }}
          >
            Coba lagi
          </Button>
        </StatePanel>
      ) : (
        <>
          {overTotal && o ? (
            <p role="alert" className="mb-3 flex items-start gap-2 rounded-2xl bg-warning-soft px-3 py-2.5 text-sm font-medium text-warning">
              <TriangleAlert className="mt-0.5 size-4 shrink-0" aria-hidden />
              Total budget kategori {formatRupiah(o.categoryBudgetTotal)} melebihi budget bulanan {formatRupiah(o.budget)}.
            </p>
          ) : null}
          <ul className="divide-y divide-border">
            {rows.map((r) => {
              const fraction = r.budget ? Math.min(1, r.spent / r.budget) : 0;
              const body = (
                <>
                  <CategoryIcon icon={r.icon} warna={r.warna} />
                  <span className="min-w-0 flex-1">
                    <span className="flex items-baseline justify-between gap-2">
                      <span className="truncate font-medium">{r.name}</span>
                      <span className="shrink-0 text-sm tabular-nums text-muted">
                        {formatRupiah(r.spent)}
                        {r.budget !== null ? ` / ${formatRupiah(r.budget)}` : ""}
                      </span>
                    </span>
                    <span
                      role="progressbar"
                      aria-label={`Terpakai ${r.name}`}
                      aria-valuemin={0}
                      aria-valuemax={100}
                      aria-valuenow={Math.round(fraction * 100)}
                      className="mt-1.5 block h-2 overflow-hidden rounded-full bg-surface-2"
                    >
                      <span className={cn("block h-full origin-left rounded-full transition-transform duration-500", FILL[r.status])} style={{ transform: `scaleX(${fraction})` }} />
                    </span>
                    <span className={cn("mt-1 block text-xs", r.status === "over" ? "font-semibold text-danger" : r.status === "hampir" ? "font-medium text-warning" : "text-muted")}>
                      {statusText(r)}
                    </span>
                  </span>
                </>
              );
              return (
                <li key={r.categoryId ?? "none"}>
                  {r.editable && r.categoryId ? (
                    <button type="button" aria-label={`Atur budget ${r.name}`} onClick={() => setEditing(r)} className="flex min-h-16 w-full items-center gap-3 py-3 text-left transition-colors active:bg-surface-2">
                      {body}
                    </button>
                  ) : (
                    <div className="flex min-h-16 items-center gap-3 py-3">{body}</div>
                  )}
                </li>
              );
            })}
          </ul>
        </>
      )}
      {editing ? <BudgetSheet key={editing.categoryId} bulan={bulan} row={editing} onClose={() => setEditing(null)} /> : null}
    </Card>
  );
}

function BudgetSheet({ bulan, row, onClose }: { bulan: Month; row: DailyCategorySpend; onClose: () => void }) {
  const put = usePutDailyBudgets();
  const [value, setValue] = useState(formatNominalInput(row.budget));
  const [error, setError] = useState<string | null>(null);

  function save(e: React.FormEvent) {
    e.preventDefault();
    if (!row.categoryId) return;
    setError(null);
    const nominal = value === "" ? 0 : parseNominal(value);
    if (nominal === null) return setError("Nominal tidak valid.");
    put.mutate(
      { bulan, items: [{ categoryId: row.categoryId, nominal }] },
      {
        onSuccess: () => {
          toast.success(nominal === 0 ? `Budget ${row.name} dihapus` : `Budget ${row.name} tersimpan`);
          onClose();
        },
        onError: (err) => setError(describeError(err)),
      },
    );
  }

  return (
    <Sheet open onOpenChange={(o) => !o && onClose()} title={`Budget ${row.name}`} description={`${formatMonth(bulan)}. Kosongkan atau isi 0 untuk menghapus budget.`}>
      <form onSubmit={save} className="space-y-4">
        <MoneyField label="Budget bulan ini" value={value} onChange={setValue} error={error ?? undefined} />
        <Button type="submit" className="h-12 w-full" disabled={put.isPending}>
          {put.isPending ? "Menyimpan…" : "Simpan"}
        </Button>
      </form>
    </Sheet>
  );
}
