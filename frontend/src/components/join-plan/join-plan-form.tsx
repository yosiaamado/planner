"use client";

import { useEffect, useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { DatePicker } from "@/components/ui/date-picker";
import { Field, Input } from "@/components/ui/field";
import { MoneyField } from "@/components/ui/money-field";
import { ApiError, describeError } from "@/lib/api/errors";
import type { DateStr } from "@/lib/api/types";
import { todayJakarta } from "@/lib/month";
import { formatNominalInput, parseNominal } from "@/lib/nominal-input";
import { ColorPicker, EmojiPicker } from "./emoji-color-picker";

const MAX_TARGET = 1_000_000_000_000;

export type JoinPlanFormValues = {
  nama: string;
  target: number;
  targetTanggal: DateStr | null;
  emoji: string | null;
  warna: string | null;
  namaTampilan?: string;
};

export type JoinPlanFieldErrors = Partial<Record<"nama" | "target" | "targetTanggal" | "namaTampilan", string>>;

type Initial = Partial<Omit<JoinPlanFormValues, "namaTampilan">>;

export function JoinPlanForm({
  ariaLabel,
  title,
  initial,
  needsName,
  pending,
  submitLabel,
  formError,
  serverErrors,
  onSubmit,
  onCancel,
}: {
  ariaLabel: string;
  title: string;
  initial?: Initial;
  needsName: boolean;
  pending: boolean;
  submitLabel: string;
  formError: string | null;
  serverErrors: JoinPlanFieldErrors;
  onSubmit: (v: JoinPlanFormValues) => void;
  onCancel: () => void;
}) {
  const [nama, setNama] = useState(initial?.nama ?? "");
  const [target, setTarget] = useState(initial?.target ? formatNominalInput(initial.target) : "");
  const [targetTanggal, setTargetTanggal] = useState<DateStr | null>(initial?.targetTanggal ?? null);
  const [emoji, setEmoji] = useState<string | null>(initial?.emoji ?? null);
  const [warna, setWarna] = useState<string | null>(initial?.warna ?? null);
  const [namaTampilan, setNamaTampilan] = useState("");
  const [local, setLocal] = useState<JoinPlanFieldErrors>({});
  const errors = { ...serverErrors, ...local };
  const today = todayJakarta();
  const formRef = useRef<HTMLFormElement>(null);
  const errorKey = (["nama", "target", "targetTanggal", "namaTampilan"] as const).filter((k) => errors[k]).join(",");

  // The form is taller than a phone screen: bring the first invalid field into view after a failed submit.
  useEffect(() => {
    if (!errorKey) return;
    formRef.current?.querySelector<HTMLElement>("[aria-invalid='true']")?.focus();
  }, [errorKey]);

  function submit(ev: React.FormEvent) {
    ev.preventDefault();
    if (pending) return;
    const next: JoinPlanFieldErrors = {};
    const n = parseNominal(target);
    if (!nama.trim()) next.nama = "Nama wajib diisi.";
    else if (nama.trim().length > 60) next.nama = "Nama maksimal 60 karakter.";
    if (n === null || n < 1 || n > MAX_TARGET) next.target = "Isi target yang valid.";
    if (needsName && !namaTampilan.trim()) next.namaTampilan = "Nama tampilan wajib diisi.";
    setLocal(next);
    if (Object.keys(next).length > 0) return;
    onSubmit({
      nama: nama.trim(),
      target: n as number,
      targetTanggal,
      emoji,
      warna,
      ...(needsName ? { namaTampilan: namaTampilan.trim() } : {}),
    });
  }

  function clearLocal(k: keyof JoinPlanFieldErrors) {
    if (local[k]) setLocal((p) => ({ ...p, [k]: undefined }));
  }

  return (
    <form ref={formRef} onSubmit={submit} noValidate aria-label={ariaLabel} className="space-y-4 rounded-2xl border border-border bg-surface p-5 shadow-card">
      <h2 className="text-base font-semibold">{title}</h2>
      <Field label="Nama tujuan" error={errors.nama}>
        {(p) => (
          <Input
            {...p}
            maxLength={60}
            autoComplete="off"
            placeholder="Contoh: Liburan Bali"
            value={nama}
            onChange={(e) => {
              setNama(e.target.value);
              clearLocal("nama");
            }}
          />
        )}
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <MoneyField
          label="Target"
          value={target}
          onChange={(v) => {
            setTarget(v);
            clearLocal("target");
          }}
          error={errors.target}
        />
        <Field label="Tanggal target (opsional)" error={errors.targetTanggal}>
          {(p) => (
            <div className="flex items-center gap-2">
              <div className="min-w-0 flex-1">
                <DatePicker {...p} value={targetTanggal} min={today} onValueChange={setTargetTanggal} />
              </div>
              {targetTanggal ? (
                <Button variant="ghost" className="shrink-0" aria-label="Hapus tanggal target" onClick={() => setTargetTanggal(null)}>
                  Hapus
                </Button>
              ) : null}
            </div>
          )}
        </Field>
      </div>
      <EmojiPicker value={emoji} onChange={setEmoji} />
      <ColorPicker value={warna} onChange={setWarna} />
      {needsName ? (
        <Field label="Nama tampilan" hint="Nama ini terlihat oleh anggota lain." error={errors.namaTampilan}>
          {(p) => (
            <Input
              {...p}
              maxLength={100}
              autoComplete="name"
              value={namaTampilan}
              onChange={(e) => {
                setNamaTampilan(e.target.value);
                clearLocal("namaTampilan");
              }}
            />
          )}
        </Field>
      ) : null}
      {/* Next to the buttons so it is on screen right after submit. */}
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}
      <div className="flex gap-3">
        <Button variant="secondary" className="flex-1" onClick={onCancel} disabled={pending}>
          Batal
        </Button>
        <Button type="submit" className="flex-1" disabled={pending}>
          {pending ? "Menyimpan…" : submitLabel}
        </Button>
      </div>
    </form>
  );
}

export function splitError(err: unknown): { fields: JoinPlanFieldErrors; formError: string | null } {
  const fields: JoinPlanFieldErrors = {};
  const other: string[] = [];
  if (err instanceof ApiError && err.errors) {
    for (const [k, msgs] of Object.entries(err.errors)) {
      if (!msgs[0]) continue;
      if (k === "nama" || k === "target" || k === "targetTanggal" || k === "namaTampilan") fields[k] = msgs[0];
      else other.push(msgs[0]);
    }
  }
  if (Object.keys(fields).length === 0 && other.length === 0) return { fields, formError: describeError(err) };
  return { fields, formError: other.length > 0 ? other.join(" ") : null };
}
