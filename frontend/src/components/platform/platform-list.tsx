"use client";

import { Archive, ArchiveRestore, Pencil, Plus, RefreshCw } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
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

  function toggleArchive(p: Platform) {
    const next = p.isActive;
    archive.mutate(
      { id: p.id, archive: next },
      {
        onSuccess: () =>
          toast.success(next ? `${p.name} diarsipkan` : `${p.name} diaktifkan lagi`, {
            action: next ? { label: "Urungkan", onClick: () => archive.mutate({ id: p.id, archive: false }) } : undefined,
          }),
        onError: (e) => toast.error(describeError(e)),
      },
    );
  }

  const items = q.data ?? [];

  return (
    <div className="space-y-6">
      <header className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">Platform</h1>
          <p className="text-sm text-muted">Sumber pemasukan, tagihan rutin, dan cicilan yang Anda lacak.</p>
        </div>
        <Button onClick={() => setSheet({ open: true })}>
          <Plus className="size-4" aria-hidden />
          Tambah platform
        </Button>
      </header>

      <label className="flex min-h-11 w-fit cursor-pointer items-center gap-3 text-sm">
        <input type="checkbox" className="size-5 accent-(--accent)" checked={showArchived} onChange={(e) => setShowArchived(e.target.checked)} />
        Tampilkan yang diarsipkan
      </label>

      {q.isPending ? (
        <div aria-busy="true" aria-label="Memuat platform" className="space-y-3">
          <Skeleton className="h-20 rounded-2xl" />
          <Skeleton className="h-20 rounded-2xl" />
          <Skeleton className="h-20 rounded-2xl" />
        </div>
      ) : q.isError ? (
        <div role="alert" className="space-y-3 rounded-2xl border border-border bg-surface p-6 text-center">
          <p className="font-semibold">Platform belum bisa dimuat</p>
          <p className="text-sm text-muted">{describeError(q.error)}</p>
          <Button onClick={() => void q.refetch()}>
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </div>
      ) : items.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-border bg-surface p-8 text-center">
          <p className="font-semibold">Belum ada platform</p>
          <p className="mx-auto mt-1 max-w-sm text-sm text-muted">Tambahkan gaji, tagihan rutin, atau cicilan pertama Anda agar bisa direncanakan dan dicatat.</p>
          <Button className="mt-4" onClick={() => setSheet({ open: true })}>
            <Plus className="size-4" aria-hidden />
            Tambah platform
          </Button>
        </div>
      ) : (
        JENIS_ORDER.map((jenis) => {
          const group = items.filter((p) => p.jenis === jenis);
          if (group.length === 0) return null;
          return (
            <section key={jenis} aria-labelledby={`g-${jenis}`}>
              <h2 id={`g-${jenis}`} className="mb-2 text-xs font-medium uppercase tracking-wider text-muted">
                {JENIS_LABEL[jenis]}
              </h2>
              <ul className="divide-y divide-border overflow-hidden rounded-2xl border border-border bg-surface">
                {group.map((p) => (
                  <li key={p.id} className="flex items-center gap-3 px-4 py-3">
                    <span aria-hidden className="size-3 shrink-0 rounded-full border border-border" style={{ background: p.warna ?? "transparent" }} />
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

      <PlatformFormSheet
        key={sheet.platform?.id ?? "new"}
        open={sheet.open}
        onOpenChange={(open) => setSheet((s) => ({ ...s, open }))}
        platform={sheet.platform}
      />
    </div>
  );
}
