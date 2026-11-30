"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Field, Input } from "@/components/ui/field";
import { Sheet } from "@/components/ui/sheet";
import { describePlanError, useSetCell, type PlanCell } from "@/lib/api/plans";
import { formatMonth } from "@/lib/month";
import { maskNominal, parseNominal } from "@/lib/nominal-input";

export type CellTarget = { platformId: string; name: string; bulan: string; cell?: PlanCell };

export function CellEditorSheet({ target, onClose }: { target: CellTarget | null; onClose: () => void }) {
  return (
    <Sheet open={target !== null} onOpenChange={(o) => !o && onClose()} title="Ubah rencana" description={target ? `${target.name} · ${formatMonth(target.bulan)}` : undefined}>
      {target ? <EditorForm key={`${target.platformId}-${target.bulan}`} target={target} onDone={onClose} /> : null}
    </Sheet>
  );
}

function EditorForm({ target, onDone }: { target: CellTarget; onDone: () => void }) {
  const save = useSetCell();
  const existing = target.cell?.manualNominal ?? 0;
  const [text, setText] = useState(existing > 0 ? maskNominal(String(existing)) : "");
  const [catatan, setCatatan] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);

  function send(nominal: number) {
    setFormError(null);
    save.mutate(
      { platformId: target.platformId, bulan: target.bulan, nominal, ...(catatan.trim() ? { catatan: catatan.trim() } : {}) },
      {
        onSuccess: () => {
          toast.success(nominal === 0 ? "Rencana dikosongkan" : "Rencana tersimpan");
          onDone();
        },
        onError: (e) => setFormError(describePlanError(e)),
      },
    );
  }

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (save.isPending) return;
    const n = parseNominal(text);
    if (n === null) return setError("Isi nominal, atau pilih Kosongkan.");
    if (n > 1_000_000_000_000) return setError("Nominal terlalu besar.");
    setError(null);
    send(n);
  }

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-4">
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}
      <Field label="Nominal rencana" error={error ?? undefined}>
        {(p) => (
          <div className="relative">
            <span aria-hidden className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-sm font-medium text-muted">Rp</span>
            <Input {...p} inputMode="numeric" autoComplete="off" placeholder="0" className="pl-10 text-lg font-semibold tabular-nums sm:text-lg" value={text} onChange={(e) => setText(maskNominal(e.target.value))} />
          </div>
        )}
      </Field>
      <Field label="Catatan (opsional)">
        {(p) => <Input {...p} maxLength={200} autoComplete="off" value={catatan} onChange={(e) => setCatatan(e.target.value)} />}
      </Field>
      <div className="flex gap-3">
        {existing > 0 ? (
          <Button variant="secondary" className="flex-1" disabled={save.isPending} onClick={() => send(0)}>
            Kosongkan
          </Button>
        ) : null}
        <Button type="submit" className="flex-1" disabled={save.isPending}>
          {save.isPending ? "Menyimpan…" : "Simpan"}
        </Button>
      </div>
    </form>
  );
}
