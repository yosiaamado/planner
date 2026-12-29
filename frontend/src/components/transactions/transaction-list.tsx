"use client";

import { ArrowDownLeft, ArrowUpRight, Pencil, Plus, RefreshCw, Scale, Trash2 } from "lucide-react";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useMemo, useRef, useState } from "react";
import { toast } from "sonner";
import { BalanceAdjustSheet } from "@/components/balance/balance-adjust-sheet";
import { EntrySheet } from "@/components/daily/entry-sheet";
import { PageHeader } from "@/components/ui/page-header";
import { StatePanel } from "@/components/ui/state-panel";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import type { DailyEntry } from "@/lib/api/daily";
import { describeError } from "@/lib/api/errors";
import { usePlatforms } from "@/lib/api/platforms";
import { useDeleteTransaction, useTransactions, type Transaction } from "@/lib/api/transactions";
import { JENIS_LABEL, type Jenis } from "@/lib/api/types";
import { formatRupiah } from "@/lib/format";
import { addMonths, formatDateShort, formatMonth } from "@/lib/month";
import { useCurrentMonth } from "@/lib/use-current-month";
import { cn } from "@/lib/utils";
import { TransactionFilterBar, type TransactionFilterValue } from "./transaction-filters";
import { TransactionFormSheet } from "./transaction-form-sheet";

const JENISES = new Set(["pemasukan", "pemasukan_tambahan", "biaya_tetap", "pengeluaran_rutin", "cicilan_utang"]);

export function TransactionList() {
  const router = useRouter();
  const params = useSearchParams();
  const initialJenis = params.get("jenis") ?? "";
  const [filters, setFilters] = useState<TransactionFilterValue>({
    bulan: params.get("bulan") ?? "",
    platformId: params.get("platformId") ?? "",
    jenis: (JENISES.has(initialJenis) ? initialJenis : "") as Jenis | "",
    q: params.get("q") ?? "",
  });
  const filtersRef = useRef(filters);
  const [searchText, setSearchText] = useState(filters.q);
  const [page, setPage] = useState(Math.max(1, Number(params.get("page")) || 1));
  const [editing, setEditing] = useState<Transaction | null>(null);
  const [deleting, setDeleting] = useState<Transaction | null>(null);
  const [creating, setCreating] = useState(false);
  const [adjusting, setAdjusting] = useState(false);

  const platforms = usePlatforms(true);
  const q = useTransactions({
    bulan: filters.bulan || undefined,
    platformId: filters.platformId || undefined,
    jenis: filters.jenis || undefined,
    q: filters.q || undefined,
    page,
  });

  function sync(next: TransactionFilterValue, nextPage: number) {
    const p = new URLSearchParams();
    if (next.bulan) p.set("bulan", next.bulan);
    if (next.platformId) p.set("platformId", next.platformId);
    if (next.jenis) p.set("jenis", next.jenis);
    if (next.q) p.set("q", next.q);
    if (nextPage > 1) p.set("page", String(nextPage));
    router.replace(p.size ? `/catat?${p}` : "/catat", { scroll: false });
  }

  function commit(next: TransactionFilterValue) {
    filtersRef.current = next;
    setFilters(next);
    setPage(1);
    sync(next, 1);
  }

  function update(patch: Partial<TransactionFilterValue>) {
    commit({ ...filtersRef.current, ...patch });
  }

  function goPage(n: number) {
    setPage(n);
    sync(filtersRef.current, n);
  }

  // The debounce timer fires later than the render that scheduled it, so it reads the
  // latest filters and callbacks through refs instead of closing over stale ones.
  const updateRef = useRef(update);
  useEffect(() => {
    updateRef.current = update;
  });
  useEffect(() => {
    const text = searchText.trim();
    if (text === filtersRef.current.q) return;
    const t = setTimeout(() => updateRef.current({ q: text }), 300);
    return () => clearTimeout(t);
  }, [searchText]);

  function clearAll() {
    setSearchText("");
    commit({ bulan: "", platformId: "", jenis: "", q: "" });
  }

  const { month: currentMonth } = useCurrentMonth();
  const months = useMemo(() => {
    const base = currentMonth;
    const list = Array.from({ length: 16 }, (_, i) => addMonths(base, i - 12));
    if (filters.bulan && !list.includes(filters.bulan)) list.push(filters.bulan);
    return list.sort().reverse();
  }, [filters.bulan, currentMonth]);

  const activeCount = [filters.bulan, filters.platformId, filters.jenis, filters.q].filter(Boolean).length;
  const data = q.data;
  const platformName = platforms.data?.find((p) => p.id === filters.platformId)?.name;

  const grouped = useMemo(() => {
    const map = new Map<string, Transaction[]>();
    for (const t of data?.items ?? []) map.set(t.tanggal, [...(map.get(t.tanggal) ?? []), t]);
    return [...map.entries()];
  }, [data]);

  return (
    <div className="space-y-4">
      <PageHeader
        title="Catat"
        eyebrow="Riwayat transaksi"
        description="Semua transaksi yang sudah terjadi."
        actions={
          <>
            <Button variant="secondary" onClick={() => setAdjusting(true)}>
              <Scale className="size-4" aria-hidden />
              Sesuaikan saldo
            </Button>
            <Button onClick={() => setCreating(true)}>
              <Plus className="size-4" aria-hidden />
              Catat transaksi
            </Button>
          </>
        }
      />

      <TransactionFilterBar
        value={filters}
        onChange={update}
        searchText={searchText}
        onSearchChange={setSearchText}
        platforms={platforms.data ?? []}
        months={months}
        activeCount={activeCount}
        onClear={clearAll}
      />

      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat transaksi" className="space-y-2">
          {[0, 1, 2, 3, 4].map((i) => <Skeleton key={i} className="h-16 rounded-3xl" />)}
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Transaksi belum bisa dimuat" description={describeError(q.error)}>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </StatePanel>
      ) : data && data.total === 0 ? (
        activeCount === 0 ? (
          <StatePanel kind="empty" title="Belum ada transaksi" description="Catat gaji, tagihan, atau cicilan yang baru dibayar. Dashboard dan proyeksi ikut diperbarui.">
            <Button onClick={() => setCreating(true)}>
              <Plus className="size-4" aria-hidden />
              Catat transaksi pertama
            </Button>
          </StatePanel>
        ) : (
          <StatePanel
            kind="no-results"
            title="Tidak ada transaksi yang cocok"
            description={[
              filters.q ? `kata “${filters.q}”` : null,
              filters.bulan ? formatMonth(filters.bulan) : null,
              platformName ? platformName : null,
              filters.jenis ? JENIS_LABEL[filters.jenis] : null,
            ].filter(Boolean).join(" · ")}
          >
            <Button variant="secondary" onClick={clearAll}>
              Hapus filter
            </Button>
          </StatePanel>
        )
      ) : data ? (
        <>
          <p aria-live="polite" className="px-1 text-sm text-muted tabular-nums">
            Menampilkan {(data.page - 1) * data.pageSize + 1}–{(data.page - 1) * data.pageSize + data.items.length} dari {data.total} transaksi
          </p>
          <div className={cn("space-y-4", q.isFetching && "opacity-70 transition-opacity")}>
            {grouped.map(([tanggal, items]) => (
              <section key={tanggal} aria-label={formatDateShort(tanggal)}>
                <h2 className="mb-2 px-1 text-xs font-medium uppercase tracking-wider text-muted">{formatDateShort(tanggal)}</h2>
                <ul className="divide-y divide-border overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
                  {items.map((t) => (
                    <TransactionRow key={t.id} t={t} onEdit={() => setEditing(t)} onDelete={() => setDeleting(t)} />
                  ))}
                </ul>
              </section>
            ))}
          </div>
          {data.total > data.pageSize ? (
            <nav aria-label="Halaman transaksi" className="flex items-center justify-between gap-3">
              <Button variant="secondary" disabled={data.page <= 1} onClick={() => goPage(data.page - 1)}>
                Sebelumnya
              </Button>
              <span className="text-sm tabular-nums text-muted">
                Halaman {data.page} dari {Math.ceil(data.total / data.pageSize)}
              </span>
              <Button variant="secondary" disabled={data.page * data.pageSize >= data.total} onClick={() => goPage(data.page + 1)}>
                Berikutnya
              </Button>
            </nav>
          ) : null}
        </>
      ) : null}

      <TransactionFormSheet open={creating} onOpenChange={setCreating} />
      <BalanceAdjustSheet open={adjusting} onOpenChange={setAdjusting} />
      {editing && editing.dailyCategoryId ? (
        <EntrySheet key={editing.id} open onOpenChange={(o) => !o && setEditing(null)} entry={toDailyEntry(editing)} />
      ) : editing ? (
        <TransactionFormSheet key={editing.id} open onOpenChange={(o) => !o && setEditing(null)} transaction={editing} />
      ) : null}
      <DeleteSheet
        transaction={deleting}
        onClose={() => setDeleting(null)}
        onDeleted={() => {
          if (data && data.items.length === 1 && page > 1) goPage(page - 1);
        }}
      />
    </div>
  );
}

// Daily rows are edited through the daily API; icon and colour are not needed by the edit sheet.
function toDailyEntry(t: Transaction): DailyEntry {
  return {
    id: t.id, kind: t.dailyKind ?? "expense", tanggal: t.tanggal, bulan: t.bulanAnggaran, nominal: t.nominal, catatan: t.keterangan,
    categoryId: t.dailyCategoryId ?? "", categoryName: t.dailyCategoryName ?? "", categoryIcon: "circle-ellipsis", categoryWarna: "#94A3B8",
    platformId: t.platformId, createdAt: t.createdAt, updatedAt: t.updatedAt,
  };
}

function TransactionRow({ t, onEdit, onDelete }: { t: Transaction; onEdit: () => void; onDelete: () => void }) {
  const income = t.jenis === "pemasukan" || t.jenis === "pemasukan_tambahan";
  const shiftedMonth = t.bulanAnggaran !== t.tanggal.slice(0, 7);
  return (
    <li className="flex items-center gap-2 px-4 py-3 transition-colors hover:bg-surface-2/60">
      <span
        aria-hidden
        className={cn("mr-1 hidden size-10 shrink-0 items-center sm:flex justify-center rounded-full", income ? "bg-success-soft text-success" : "bg-surface-2 text-muted")}
      >
        {income ? <ArrowDownLeft className="size-4" /> : <ArrowUpRight className="size-4" />}
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate font-medium">{t.platformName}</p>
        <p className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-muted">
          <span>{JENIS_LABEL[t.jenis]}</span>
          {t.dailyCategoryId ? <Badge tone="accent" className="whitespace-nowrap">Daily · {t.dailyCategoryName}</Badge> : null}
          {shiftedMonth ? <Badge className="whitespace-nowrap">Anggaran {formatMonth(t.bulanAnggaran)}</Badge> : null}
        </p>
        {t.keterangan ? <p className="truncate text-sm text-muted">{t.keterangan}</p> : null}
      </div>
      <p className={cn("shrink-0 text-right font-semibold tabular-nums", income && "text-success")}>
        {income ? "+" : "-"}
        {formatRupiah(t.nominal)}
      </p>
      <Button variant="ghost" className="px-3" aria-label={`Ubah transaksi ${t.platformName} ${formatDateShort(t.tanggal)}`} onClick={onEdit}>
        <Pencil className="size-4" aria-hidden />
      </Button>
      <Button variant="ghost" className="px-3" aria-label={`Hapus transaksi ${t.platformName} ${formatDateShort(t.tanggal)}`} onClick={onDelete}>
        <Trash2 className="size-4" aria-hidden />
      </Button>
    </li>
  );
}

function DeleteSheet({ transaction, onClose, onDeleted }: { transaction: Transaction | null; onClose: () => void; onDeleted: () => void }) {
  const del = useDeleteTransaction();
  const [error, setError] = useState<string | null>(null);
  return (
    <Sheet open={transaction !== null} onOpenChange={(o) => { if (!o) { setError(null); onClose(); } }} title="Hapus transaksi?" description={transaction ? `${transaction.platformName} · ${formatRupiah(transaction.nominal)} · ${formatDateShort(transaction.tanggal)}` : undefined}>
      <div className="space-y-4">
        <p className="text-sm text-muted">Saldo, status tagihan, dan proyeksi dihitung ulang. Tindakan ini tidak bisa diurungkan.</p>
        {error ? (
          <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">{error}</div>
        ) : null}
        <div className="flex gap-3">
          <Button variant="secondary" className="flex-1" onClick={onClose}>Batal</Button>
          <Button
            variant="danger"
            className="flex-1"
            disabled={del.isPending}
            onClick={() =>
              transaction &&
              del.mutate(transaction.id, {
                onSuccess: () => {
                  toast.success("Transaksi dihapus");
                  onDeleted();
                  onClose();
                },
                onError: (e) => setError(describeError(e)),
              })
            }
          >
            {del.isPending ? "Menghapus…" : "Ya, hapus"}
          </Button>
        </div>
      </div>
    </Sheet>
  );
}
