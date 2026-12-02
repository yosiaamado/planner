"use client";

import { RoundCheck } from "@/components/ui/round-check";
import { Archive, ArchiveRestore, Pencil, Plus, RefreshCw } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { PageHeader } from "@/components/ui/page-header";
import { StatePanel } from "@/components/ui/state-panel";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { describeError } from "@/lib/api/errors";
import { useArchivePlatform, usePlatforms, type Platform } from "@/lib/api/platforms";
import { JENIS_LABEL, JENIS_ORDER } from "@/lib/api/types";
import { PlatformFormSheet } from "./platform-form-sheet";

export function PlatformList() {
  const [showArchived, setShowArchived] = useState(false);
  const q = usePlatforms(showArchived);
  const archive = useArchivePlatform();
  const [sheet, setSheet] = useState<{ open: boolean; platform?: Platform }>({ open: false });

  const [confirming, setConfirming] = useState<Platform | null>(null);
  const [confirmError, setConfirmError] = useState<string | null>(null);

  function closeConfirm() {
    setConfirming(null);
    setConfirmError(null);
  }

  function toggleArchive(p: Platform) {
    if (p.isActive) return setConfirming(p);
    archive.mutate(
      { id: p.id, archive: false },
      {
        onSuccess: () => toast.success(`${p.name} diaktifkan lagi`),
        onError: (e) => toast.error(describeError(e)),
      },
    );
  }

  function confirmArchive(p: Platform) {
    setConfirmError(null);
    archive.mutate(
      { id: p.id, archive: true },
      {
        onSuccess: () => {
          closeConfirm();
          toast.success(`${p.name} diarsipkan`);
        },
        onError: (e) => setConfirmError(describeError(e)),
      },
    );
  }

  const items = q.data ?? [];

  return (
    <div className="space-y-4 lg:space-y-6">
      <PageHeader
        title="Platform"
        eyebrow="Sumber dan tujuan uang"
        description="Sumber pemasukan, tagihan rutin, dan cicilan yang Anda lacak."
        actions={
          <Button onClick={() => setSheet({ open: true })}>
            <Plus className="size-4" aria-hidden />
            Tambah platform
          </Button>
        }
      />

      <label className="flex min-h-11 w-fit cursor-pointer items-center gap-3 px-1 text-sm">
        <RoundCheck label="Tampilkan yang diarsipkan" checked={showArchived} onCheckedChange={setShowArchived} />
        Tampilkan yang diarsipkan
      </label>

      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat platform" className="space-y-3">
          <Skeleton className="h-20 rounded-3xl" />
          <Skeleton className="h-20 rounded-3xl" />
          <Skeleton className="h-20 rounded-3xl" />
        </div>
      ) : q.isError ? (
        <StatePanel kind="error" title="Platform belum bisa dimuat" description={describeError(q.error)}>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </StatePanel>
      ) : items.length === 0 ? (
        <StatePanel kind="empty" title="Belum ada platform" description="Tambahkan gaji, tagihan rutin, atau cicilan pertama Anda agar bisa direncanakan dan dicatat.">
          <Button onClick={() => setSheet({ open: true })}>
            <Plus className="size-4" aria-hidden />
            Tambah platform
          </Button>
        </StatePanel>
      ) : (
        JENIS_ORDER.map((jenis) => {
          const group = items.filter((p) => p.jenis === jenis);
          if (group.length === 0) return null;
          return (
            <section key={jenis} aria-labelledby={`g-${jenis}`}>
              <h2 id={`g-${jenis}`} className="mb-2 px-1 text-xs font-medium uppercase tracking-wider text-muted">
                {JENIS_LABEL[jenis]}
              </h2>
              <ul className="divide-y divide-border overflow-hidden rounded-3xl border border-border bg-surface shadow-card">
                {group.map((p) => (
                  <li key={p.id} className="flex items-center gap-3 px-5 py-3 transition-colors hover:bg-surface-2/60">
                    <span aria-hidden className="size-4 shrink-0 rounded-full border border-border-strong" style={{ background: p.warna ?? "transparent" }} />
                    <div className="min-w-0 flex-1">
                      <p className="flex flex-wrap items-center gap-2 font-medium">
                        <span className="truncate">{p.name}</span>
                        {!p.isActive ? <Badge>Diarsipkan</Badge> : null}
                      </p>
                      {p.aliases.length > 0 ? <p className="truncate text-sm text-muted">Alias: {p.aliases.join(", ")}</p> : null}
                    </div>
                    <Button variant="ghost" aria-label={`Ubah ${p.name}`} className="px-3" onClick={() => setSheet({ open: true, platform: p })}>
                      <Pencil className="size-4" aria-hidden />
                    </Button>
                    <Button
                      variant="secondary"
                      aria-label={`${p.isActive ? "Arsipkan" : "Aktifkan"} ${p.name}`}
                      className="px-3"
                      disabled={archive.isPending}
                      onClick={() => toggleArchive(p)}
                    >
                      {p.isActive ? <Archive className="size-4" aria-hidden /> : <ArchiveRestore className="size-4" aria-hidden />}
                      <span className="hidden sm:inline">{p.isActive ? "Arsipkan" : "Aktifkan"}</span>
                    </Button>
                  </li>
                ))}
              </ul>
            </section>
          );
        })
      )}

      <Sheet open={confirming !== null} onOpenChange={(o) => !o && closeConfirm()} title={confirming ? `Arsipkan ${confirming.name}?` : "Arsipkan platform?"}>
        <div className="space-y-4">
          <p className="text-sm text-muted">Rencana bulan ini dan ke depan yang belum ada realisasinya akan dihapus. Histori bulan lalu tetap ada di Ringkasan.</p>
          {confirmError ? (
            <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
              {confirmError}
            </div>
          ) : null}
          <div className="flex gap-3">
            <Button variant="secondary" className="flex-1" onClick={closeConfirm}>
              Batal
            </Button>
            <Button variant="danger" className="flex-1" disabled={archive.isPending} onClick={() => confirming && confirmArchive(confirming)}>
              {archive.isPending ? "Mengarsipkan…" : "Arsipkan"}
            </Button>
          </div>
        </div>
      </Sheet>

      <PlatformFormSheet
        key={sheet.platform?.id ?? "new"}
        open={sheet.open}
        onOpenChange={(open) => setSheet((s) => ({ ...s, open }))}
        platform={sheet.platform}
      />
    </div>
  );
}
