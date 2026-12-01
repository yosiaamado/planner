"use client";

import { RefreshCw } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Field } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { useDailyEntryCounts, useDailyLinks, usePutDailyLinks, type DailyKind, type DailyLinks } from "@/lib/api/daily-reports";
import { describeError } from "@/lib/api/errors";
import { usePlatforms, type Platform } from "@/lib/api/platforms";

type Draft = Record<DailyKind, string | null>;

const KIND_LABEL: Record<DailyKind, string> = { expense: "pengeluaran", income: "pemasukan" };

export function DailyLinksForm() {
  const links = useDailyLinks();
  const platforms = usePlatforms();
  return (
    <Card index={2} aria-labelledby="dl-title">
      <h2 id="dl-title" className="text-base font-semibold">
        Daily Budget
      </h2>
      <p className="mb-4 text-sm text-muted">
        Catatan harian otomatis menjadi realisasi platform yang ditautkan di sini. Rencana platform pengeluaran menjadi budget bulanan.
      </p>
      {links.data && platforms.data ? (
        <Form key={JSON.stringify(links.data)} links={links.data} platforms={platforms.data} />
      ) : links.isError || platforms.isError ? (
        <div role="alert" className="space-y-3 rounded-lg bg-danger-soft p-4 text-sm text-danger">
          <p className="font-medium">Pengaturan Daily Budget belum bisa dimuat. {describeError(links.error ?? platforms.error)}</p>
          <Button
            variant="secondary"
            onClick={() => {
              void links.refetch();
              void platforms.refetch();
            }}
          >
            <RefreshCw className="size-4" aria-hidden />
            Coba lagi
          </Button>
        </div>
      ) : (
        <div aria-busy="true" aria-label="Memuat pengaturan Daily Budget" className="space-y-4">
          <Skeleton className="h-11" />
          <Skeleton className="h-11" />
        </div>
      )}
    </Card>
  );
}

function Form({ links, platforms }: { links: DailyLinks; platforms: Platform[] }) {
  const save = usePutDailyLinks();
  const [draft, setDraft] = useState<Draft>({ expense: links.expense?.platformId ?? null, income: links.income?.platformId ?? null });
  const [confirming, setConfirming] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const options = {
    expense: platforms.filter((p) => p.isActive && p.jenis === "pengeluaran_rutin").map((p) => ({ value: p.id, label: p.name })),
    income: platforms.filter((p) => p.isActive && (p.jenis === "pemasukan_tambahan" || p.jenis === "pemasukan")).map((p) => ({ value: p.id, label: p.name })),
  };
  const nameOf = (id: string | null) => platforms.find((p) => p.id === id)?.name ?? "";

  const complete = draft.expense !== null && draft.income !== null;
  const changed = draft.expense !== links.expense?.platformId || draft.income !== links.income?.platformId;
  const unsaved = links.expense?.persisted === false || links.income?.persisted === false;
  const moving = (["expense", "income"] as const).filter((k) => links[k]?.persisted && draft[k] !== links[k]?.platformId);

  function submit() {
    if (draft.expense === null || draft.income === null) return;
    setError(null);
    setConfirming(false);
    save.mutate(
      { expensePlatformId: draft.expense, incomePlatformId: draft.income },
      {
        onSuccess: (r) => {
          const n = r.movedEntries.expense + r.movedEntries.income;
          toast.success("Pengaturan Daily Budget tersimpan", n > 0 ? { description: `${n} catatan harian dipindahkan.` } : undefined);
        },
        onError: (e) => setError(describeError(e)),
      },
    );
  }

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (save.isPending || !complete) return;
    if (moving.length > 0) setConfirming(true);
    else submit();
  }

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-4">
      <div className="grid gap-4 sm:grid-cols-2">
        {(["expense", "income"] as const).map((k) => (
          <Field
            key={k}
            label={k === "expense" ? "Platform pengeluaran harian" : "Platform pemasukan harian"}
            hint={
              options[k].length === 0
                ? `Belum ada platform ${k === "expense" ? "pengeluaran rutin" : "pemasukan"} aktif. Buat dulu di halaman Platform.`
                : links[k]?.persisted === false
                  ? "Dipilih otomatis. Tersimpan saat catatan pertama dibuat, atau saat Anda menyimpan."
                  : undefined
            }
          >
            {(p) => (
              <Select
                {...p}
                value={draft[k]}
                options={options[k]}
                placeholder="Pilih platform"
                disabled={options[k].length === 0}
                onValueChange={(v) => setDraft((d) => ({ ...d, [k]: v }))}
              />
            )}
          </Field>
        ))}
      </div>
      {error ? (
        <p role="alert" className="text-sm font-medium text-danger">
          {error}
        </p>
      ) : null}
      <Button type="submit" disabled={!complete || (!changed && !unsaved) || save.isPending}>
        {save.isPending ? "Menyimpan…" : "Simpan"}
      </Button>

      <Sheet open={confirming} onOpenChange={setConfirming} title="Pindahkan catatan harian?">
        {confirming ? <Confirm kinds={moving} nameOf={(k) => nameOf(draft[k])} onCancel={() => setConfirming(false)} onConfirm={submit} /> : null}
      </Sheet>
    </form>
  );
}

function Confirm({ kinds, nameOf, onCancel, onConfirm }: { kinds: DailyKind[]; nameOf: (k: DailyKind) => string; onCancel: () => void; onConfirm: () => void }) {
  const counts = useDailyEntryCounts(true);
  return (
    <div className="space-y-4">
      <div className="space-y-2 text-sm">
        {kinds.map((k) => (
          <p key={k}>
            Pindahkan {counts.data ? `${counts.data[k]} catatan harian` : `semua catatan ${KIND_LABEL[k]} harian`} ke {nameOf(k)}?
          </p>
        ))}
        <p className="text-muted">Realisasi bulan-bulan sebelumnya ikut pindah.</p>
      </div>
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <Button variant="secondary" onClick={onCancel}>
          Batal
        </Button>
        <Button onClick={onConfirm}>Pindahkan</Button>
      </div>
    </div>
  );
}
