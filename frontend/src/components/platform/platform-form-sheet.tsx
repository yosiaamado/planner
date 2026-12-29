"use client";

import { Trash2 } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DueDayField } from "@/components/ui/due-day-field";
import { Field, Input } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import { Sheet } from "@/components/ui/sheet";
import { ApiError, describeError } from "@/lib/api/errors";
import { useDeletePlatform, useSavePlatform, type Platform } from "@/lib/api/platforms";
import { JENIS_LABEL, JENIS_ORDER, type Jenis } from "@/lib/api/types";

type Errors = Partial<Record<"name" | "jenis" | "aliases" | "warna" | "catatan", string>>;

export function parseAliases(raw: string): string[] {
  const seen = new Set<string>();
  for (const part of raw.split(",")) {
    const a = part.trim();
    if (a) seen.add(a);
  }
  return [...seen];
}

export function PlatformFormSheet({ open, onOpenChange, platform }: { open: boolean; onOpenChange: (o: boolean) => void; platform?: Platform }) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange} title={platform ? "Ubah platform" : "Tambah platform"} description="Sumber pemasukan, biaya tetap, pengeluaran rutin, atau cicilan utang.">
      <PlatformForm platform={platform} onDone={() => onOpenChange(false)} />
    </Sheet>
  );
}

function PlatformForm({ platform, onDone }: { platform?: Platform; onDone: () => void }) {
  const save = useSavePlatform(platform?.id);
  const del = useDeletePlatform();
  const [name, setName] = useState(platform?.name ?? "");
  const [jenis, setJenis] = useState<Jenis>(platform?.jenis ?? "cicilan_utang");
  const [aliases, setAliases] = useState(platform?.aliases.join(", ") ?? "");
  const [warna, setWarna] = useState<string | null>(platform?.warna ?? null);
  const [catatan, setCatatan] = useState(platform?.catatan ?? "");
  const [dueDay, setDueDay] = useState<number | null>(platform?.tanggalJatuhTempo ?? null);
  const isBill = jenis === "cicilan_utang" || jenis === "biaya_tetap" || jenis === "pengeluaran_rutin";
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [confirmDelete, setConfirmDelete] = useState(false);

  function validate(): Errors {
    const e: Errors = {};
    const n = name.trim();
    if (!n) e.name = "Nama wajib diisi.";
    else if (n.length > 60) e.name = "Nama maksimal 60 karakter.";
    const list = parseAliases(aliases);
    if (list.length > 20) e.aliases = "Maksimal 20 alias.";
    else if (list.some((a) => a.length > 60)) e.aliases = "Tiap alias maksimal 60 karakter.";
    if (catatan.length > 500) e.catatan = "Catatan maksimal 500 karakter.";
    return e;
  }

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (save.isPending) return;
    const e = validate();
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length > 0) {
      setTimeout(() => document.querySelector<HTMLElement>("form [aria-invalid='true']")?.focus(), 0);
      return;
    }
    save.mutate(
      {
        name: name.trim(),
        jenis,
        aliases: parseAliases(aliases),
        warna,
        catatan: catatan.trim() || null,
        ...(isBill && dueDay !== (platform?.tanggalJatuhTempo ?? null) ? { tanggalJatuhTempo: dueDay ?? 0 } : {}),
        ...(platform ? { sortOrder: platform.sortOrder } : {}),
      },
      {
        onSuccess: (saved) => {
          toast.success(`${saved.name} tersimpan`);
          onDone();
        },
        onError: (err) => {
          const mapped: Errors = {};
          if (err instanceof ApiError) {
            if (err.code === "PLATFORM_NAME_TAKEN") mapped.name = "Nama sudah dipakai platform lain, termasuk yang diarsipkan.";
            else if (err.code === "ALIAS_TAKEN") mapped.aliases = `Alias "${String(err.extra.alias ?? "")}" sudah dipakai platform lain.`;
            else if (err.code === "PLATFORM_JENIS_LOCKED") mapped.jenis = "Jenis tidak bisa diubah karena platform ini dipakai oleh pinjaman.";
            else if (err.errors) {
              for (const [k, v] of Object.entries(err.errors)) {
                const key = k.split("[")[0] as keyof Errors;
                if (["name", "jenis", "aliases", "warna", "catatan"].includes(key)) mapped[key] = v[0];
              }
            }
          }
          setErrors(mapped);
          if (Object.keys(mapped).length === 0) setFormError(describeError(err));
        },
      },
    );
  }

  function onDelete() {
    if (!platform) return;
    del.mutate(platform.id, {
      onSuccess: () => {
        toast.success(`${platform.name} dihapus`);
        onDone();
      },
      onError: (err) => {
        setConfirmDelete(false);
        setFormError(describeError(err));
      },
    });
  }

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-4">
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}

      <Field label="Nama" error={errors.name}>
        {(p) => <Input {...p} maxLength={60} autoComplete="off" value={name} onChange={(e) => setName(e.target.value)} />}
      </Field>

      <Field label="Jenis" error={errors.jenis}>
        {(p) => (
          <Select {...p} value={jenis} onValueChange={(v) => setJenis(v as Jenis)} options={JENIS_ORDER.map((j) => ({ value: j, label: JENIS_LABEL[j] }))} />
        )}
      </Field>

      {isBill ? <DueDayField value={dueDay} onChange={setDueDay} hint="Muncul di notifikasi kalau lewat tanggal ini dan tagihannya belum lunas." /> : null}

      <Field label="Alias (opsional)" error={errors.aliases} hint="Pisahkan dengan koma. Dipakai untuk mencocokkan nama di data lama.">
        {(p) => <Input {...p} autoComplete="off" value={aliases} onChange={(e) => setAliases(e.target.value)} />}
      </Field>

      <Field label="Catatan (opsional)" error={errors.catatan}>
        {(p) => <Input {...p} maxLength={500} autoComplete="off" value={catatan} onChange={(e) => setCatatan(e.target.value)} />}
      </Field>

      <Field label="Warna penanda (opsional)" error={errors.warna}>
        {(p) => (
          <div className="flex items-center gap-3">
            <input
              {...p}
              type="color"
              value={warna ?? "#0f766e"}
              onChange={(e) => setWarna(e.target.value)}
              className="h-11 w-16 cursor-pointer rounded-lg border border-border bg-surface p-1"
            />
            {warna ? (
              <Button variant="ghost" onClick={() => setWarna(null)}>
                Hapus warna
              </Button>
            ) : (
              <span className="text-sm text-muted">Belum dipilih</span>
            )}
          </div>
        )}
      </Field>

      <Button type="submit" className="w-full" disabled={save.isPending}>
        {save.isPending ? "Menyimpan…" : "Simpan"}
      </Button>

      {platform ? (
        <div className="border-t border-border pt-4">
          {platform.hasData ? (
            <p className="text-sm text-muted">Platform ini punya rencana, transaksi, atau pinjaman sehingga tidak bisa dihapus. Arsipkan saja agar tidak muncul di formulir.</p>
          ) : confirmDelete ? (
            <div className="space-y-3">
              <p className="text-sm font-medium">Hapus {platform.name} secara permanen?</p>
              <div className="flex gap-3">
                <Button variant="secondary" className="flex-1" onClick={() => setConfirmDelete(false)}>
                  Batal
                </Button>
                <Button variant="danger" className="flex-1" onClick={onDelete} disabled={del.isPending}>
                  {del.isPending ? "Menghapus…" : "Ya, hapus"}
                </Button>
              </div>
            </div>
          ) : (
            <Button variant="ghost" className="text-danger hover:text-danger" onClick={() => setConfirmDelete(true)}>
              <Trash2 className="size-4" aria-hidden />
              Hapus platform
            </Button>
          )}
        </div>
      ) : null}
    </form>
  );
}
