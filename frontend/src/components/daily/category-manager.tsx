"use client";

import { ArchiveRestore, Archive, Check, ChevronDown, ChevronUp, Pencil, Plus } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card, CardHeader } from "@/components/ui/card";
import { Field, Input } from "@/components/ui/field";
import { IconButton } from "@/components/ui/icon-button";
import { SegmentedControl } from "@/components/ui/segmented-control";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { StatePanel } from "@/components/ui/state-panel";
import {
  useArchiveDailyCategory, useCreateDailyCategory, useDailyCategories, useReorderDailyCategories, useUpdateDailyCategory,
  type DailyCategory, type DailyIcon, type DailyKind,
} from "@/lib/api/daily";
import { ApiError, describeError } from "@/lib/api/errors";
import { cn } from "@/lib/utils";
import { CategoryIcon, DAILY_ICON_NAMES } from "./category-icon";

const KINDS = [
  { value: "expense" as const, label: "Pengeluaran" },
  { value: "income" as const, label: "Pemasukan" },
];

const SWATCHES = ["#F97316", "#EF4444", "#EC4899", "#A855F7", "#6366F1", "#0EA5E9", "#14B8A6", "#22C55E", "#84CC16", "#EAB308", "#78716C", "#94A3B8"];

export function CategoryManager() {
  const [kind, setKind] = useState<DailyKind>("expense");
  const [form, setForm] = useState<{ category?: DailyCategory } | null>(null);
  const all = useDailyCategories(undefined, true);
  const archive = useArchiveDailyCategory();
  const reorder = useReorderDailyCategories();

  const list = (all.data ?? []).filter((c) => c.kind === kind).sort((a, b) => a.sortOrder - b.sortOrder);

  function move(index: number, delta: -1 | 1) {
    const ids = list.map((c) => c.id);
    const [moved] = ids.splice(index, 1);
    ids.splice(index + delta, 0, moved);
    reorder.mutate({ kind, ids }, { onError: (e) => toast.error(describeError(e)) });
  }

  function toggleArchive(c: DailyCategory) {
    archive.mutate(
      { id: c.id, archive: !c.isArchived },
      {
        onSuccess: () => toast.success(c.isArchived ? `${c.name} dipulihkan` : `${c.name} diarsipkan`),
        onError: (e) => toast.error(describeError(e)),
      },
    );
  }

  return (
    <Card aria-labelledby="cat-manage-title">
      <CardHeader
        title="Kelola kategori"
        titleId="cat-manage-title"
        eyebrow="Ubah nama, ikon, urutan, atau arsipkan"
        action={
          <Button className="px-3" onClick={() => setForm({})}>
            <Plus className="size-4" aria-hidden />
            Tambah
          </Button>
        }
      />
      <SegmentedControl label="Jenis kategori" options={KINDS} value={kind} onChange={setKind} className="mb-3 w-full [&>button]:flex-1" />

      {all.isPending ? (
        <div aria-busy className="space-y-2">
          {[0, 1, 2, 3].map((i) => (
            <Skeleton key={i} className="h-14" />
          ))}
        </div>
      ) : all.isError ? (
        <StatePanel kind="error" title="Kategori belum bisa dimuat" description={describeError(all.error)}>
          <Button onClick={() => void all.refetch()}>Coba lagi</Button>
        </StatePanel>
      ) : list.length === 0 ? (
        <StatePanel kind="empty" title="Belum ada kategori" description="Tambahkan kategori agar catatan harian bisa dikelompokkan." />
      ) : (
        <ul className="divide-y divide-border">
          {list.map((c, i) => (
            <li key={c.id} className="flex items-center gap-2 py-2">
              <CategoryIcon icon={c.icon} warna={c.warna} className={c.isArchived ? "opacity-50" : undefined} />
              <div className="min-w-0 flex-1">
                <p className={cn("truncate font-medium", c.isArchived && "text-muted")}>{c.name}</p>
                <p className="text-xs text-muted">
                  {c.entryCount} catatan{c.isArchived ? " · diarsipkan" : ""}
                </p>
              </div>
              <IconButton label={`Naikkan ${c.name}`} variant="ghost" disabled={i === 0 || reorder.isPending} onClick={() => move(i, -1)}>
                <ChevronUp className="size-5" aria-hidden />
              </IconButton>
              <IconButton label={`Turunkan ${c.name}`} variant="ghost" disabled={i === list.length - 1 || reorder.isPending} onClick={() => move(i, 1)}>
                <ChevronDown className="size-5" aria-hidden />
              </IconButton>
              <IconButton label={`Ubah ${c.name}`} variant="ghost" onClick={() => setForm({ category: c })}>
                <Pencil className="size-4" aria-hidden />
              </IconButton>
              <IconButton label={c.isArchived ? `Pulihkan ${c.name}` : `Arsipkan ${c.name}`} variant="ghost" disabled={archive.isPending} onClick={() => toggleArchive(c)}>
                {c.isArchived ? <ArchiveRestore className="size-4" aria-hidden /> : <Archive className="size-4" aria-hidden />}
              </IconButton>
            </li>
          ))}
        </ul>
      )}
      {form ? <CategoryFormSheet key={form.category?.id ?? "new"} kind={kind} category={form.category} onClose={() => setForm(null)} /> : null}
    </Card>
  );
}

function CategoryFormSheet({ kind, category, onClose }: { kind: DailyKind; category?: DailyCategory; onClose: () => void }) {
  const create = useCreateDailyCategory();
  const update = useUpdateDailyCategory();
  const [name, setName] = useState(category?.name ?? "");
  const [icon, setIcon] = useState<DailyIcon>(category?.icon ?? "sparkles");
  const [warna, setWarna] = useState(category?.warna ?? SWATCHES[0]);
  const [nameError, setNameError] = useState<string | undefined>();
  const [formError, setFormError] = useState<string | null>(null);
  const pending = create.isPending || update.isPending;

  function save(e: React.FormEvent) {
    e.preventDefault();
    const trimmed = name.trim();
    setNameError(undefined);
    setFormError(null);
    if (!trimmed) return setNameError("Nama kategori wajib diisi.");
    const opts = {
      onSuccess: () => {
        toast.success(category ? "Kategori diperbarui" : "Kategori ditambahkan");
        onClose();
      },
      onError: (err: unknown) => {
        if (err instanceof ApiError && (err.code === "DAILY_CATEGORY_NAME_TAKEN" || err.errors?.name)) setNameError(err.errors?.name?.[0] ?? err.detail);
        else setFormError(describeError(err));
      },
    };
    if (category) update.mutate({ id: category.id, name: trimmed, icon, warna }, opts);
    else create.mutate({ kind, name: trimmed, icon, warna }, opts);
  }

  return (
    <Sheet open onOpenChange={(o) => !o && onClose()} title={category ? "Ubah kategori" : "Tambah kategori"} description={kind === "expense" ? "Kategori pengeluaran" : "Kategori pemasukan"}>
      <form onSubmit={save} className="space-y-4">
        <Field label="Nama" error={nameError}>
          {(p) => <Input {...p} value={name} maxLength={40} autoComplete="off" onChange={(e) => setName(e.target.value)} />}
        </Field>
        <div role="radiogroup" aria-label="Ikon" className="grid grid-cols-5 gap-2">
          {DAILY_ICON_NAMES.map((n) => (
            <button
              key={n}
              type="button"
              role="radio"
              aria-checked={icon === n}
              aria-label={`Ikon ${n}`}
              onClick={() => setIcon(n)}
              className={cn("flex size-12 items-center justify-center rounded-2xl border transition-colors", icon === n ? "border-accent bg-accent-soft" : "border-border-strong bg-surface-2")}
            >
              <CategoryIcon icon={n} warna={warna} className="size-8 bg-transparent!" />
            </button>
          ))}
        </div>
        <div role="radiogroup" aria-label="Warna" className="flex flex-wrap gap-2">
          {SWATCHES.map((hex) => (
            <button
              key={hex}
              type="button"
              role="radio"
              aria-checked={warna === hex}
              aria-label={`Warna ${hex}`}
              onClick={() => setWarna(hex)}
              className="flex size-11 items-center justify-center rounded-full border border-border-strong"
              style={{ backgroundColor: hex }}
            >
              {warna === hex ? <Check className="size-5 text-white" aria-hidden /> : null}
            </button>
          ))}
        </div>
        {formError ? (
          <p role="alert" className="text-sm font-medium text-danger">
            {formError}
          </p>
        ) : null}
        <Button type="submit" className="h-12 w-full" disabled={pending}>
          {pending ? "Menyimpan…" : "Simpan"}
        </Button>
      </form>
    </Sheet>
  );
}
