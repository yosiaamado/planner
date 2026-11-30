"use client";

import { Plus, Trash2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Field, Input, Select } from "@/components/ui/field";
import type { Platform } from "@/lib/api/platforms";
import { MonthField, MoneyField } from "./fields";
import { uid, type LineDraft, type OverrideDraft } from "./scenario-draft";

function RemoveButton({ label, onClick }: { label: string; onClick: () => void }) {
  return (
    <Button variant="ghost" aria-label={label} onClick={onClick} className="size-11 px-0">
      <Trash2 className="size-4" aria-hidden />
    </Button>
  );
}

export function LineRows({
  title,
  hint,
  addLabel,
  rows,
  onChange,
  months,
  defaultMonth,
}: {
  title: string;
  hint: string;
  addLabel: string;
  rows: LineDraft[];
  onChange: (rows: LineDraft[]) => void;
  months: string[];
  defaultMonth: string;
}) {
  const patch = (id: string, p: Partial<LineDraft>) => onChange(rows.map((r) => (r.id === id ? { ...r, ...p } : r)));
  return (
    <div className="space-y-3">
      <div>
        <h4 className="text-sm font-semibold">{title}</h4>
        <p className="text-xs text-muted">{hint}</p>
      </div>
      {rows.map((r, i) => (
        <div key={r.id} className="space-y-3 rounded-xl bg-surface-2 p-3">
          <div className="flex items-end gap-2">
            <div className="min-w-0 flex-1">
              <Field label={`Keterangan ${i + 1}`}>{(p) => <Input {...p} value={r.label} maxLength={60} onChange={(e) => patch(r.id, { label: e.target.value })} />}</Field>
            </div>
            <RemoveButton label={`Hapus ${title.toLowerCase()} ${i + 1}`} onClick={() => onChange(rows.filter((x) => x.id !== r.id))} />
          </div>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <MonthField label="Bulan" value={r.bulan} onChange={(bulan) => patch(r.id, { bulan })} options={months} />
            <MoneyField label="Nominal" value={r.nominal} onChange={(nominal) => patch(r.id, { nominal })} />
          </div>
        </div>
      ))}
      <Button variant="secondary" onClick={() => onChange([...rows, { id: uid(), label: "", bulan: defaultMonth, nominal: null }])}>
        <Plus className="size-4" aria-hidden />
        {addLabel}
      </Button>
    </div>
  );
}

export function OverrideRows({
  rows,
  onChange,
  platforms,
  months,
  defaultMonth,
}: {
  rows: OverrideDraft[];
  onChange: (rows: OverrideDraft[]) => void;
  platforms: Platform[];
  months: string[];
  defaultMonth: string;
}) {
  const patch = (id: string, p: Partial<OverrideDraft>) => onChange(rows.map((r) => (r.id === id ? { ...r, ...p } : r)));
  return (
    <div className="space-y-3">
      <div>
        <h4 className="text-sm font-semibold">Ubah rencana satu bulan</h4>
        <p className="text-xs text-muted">Ganti nominal rencana platform pada bulan tertentu, misalnya biaya hidup atau kebutuhan khusus yang digeser.</p>
      </div>
      {rows.map((r, i) => (
        <div key={r.id} className="space-y-3 rounded-xl bg-surface-2 p-3">
          <div className="flex items-end gap-2">
            <div className="min-w-0 flex-1">
              <Field label={`Platform ${i + 1}`}>
                {(p) => (
                  <Select {...p} value={r.platformId} onChange={(e) => patch(r.id, { platformId: e.target.value })}>
                    <option value="">Pilih platform</option>
                    {platforms.map((pl) => (
                      <option key={pl.id} value={pl.id}>
                        {pl.name}
                      </option>
                    ))}
                  </Select>
                )}
              </Field>
            </div>
            <RemoveButton label={`Hapus penyesuaian ${i + 1}`} onClick={() => onChange(rows.filter((x) => x.id !== r.id))} />
          </div>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <MonthField label="Bulan" value={r.bulan} onChange={(bulan) => patch(r.id, { bulan })} options={months} />
            <MoneyField label="Rencana baru" value={r.nominal} onChange={(nominal) => patch(r.id, { nominal })} hint="Isi 0 untuk menghapus rencana bulan itu." />
          </div>
        </div>
      ))}
      <Button variant="secondary" onClick={() => onChange([...rows, { id: uid(), platformId: "", bulan: defaultMonth, nominal: null }])}>
        <Plus className="size-4" aria-hidden />
        Tambah penyesuaian
      </Button>
    </div>
  );
}
