"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Field, Input } from "@/components/ui/field";
import { ApiError, describeError } from "@/lib/api/errors";
import { useChangePassword } from "@/lib/api/settings";

type Errors = Partial<Record<"currentPassword" | "newPassword" | "confirm", string>>;

export function ChangePasswordFields({ id, onDone }: { id: string; onDone?: () => void }) {
  const change = useChangePassword();
  const [current, setCurrent] = useState("");
  const [next, setNext] = useState("");
  const [confirm, setConfirm] = useState("");
  const [errors, setErrors] = useState<Errors>({});
  const [formError, setFormError] = useState<string | null>(null);

  function onSubmit(ev: React.FormEvent) {
    ev.preventDefault();
    if (change.isPending) return;
    const e: Errors = {};
    if (!current) e.currentPassword = "Isi password saat ini.";
    if (next.length < 10) e.newPassword = "Password baru minimal 10 karakter.";
    else if (next.length > 128) e.newPassword = "Password baru maksimal 128 karakter.";
    else if (next === current) e.newPassword = "Password baru harus berbeda dari yang lama.";
    if (confirm !== next) e.confirm = "Konfirmasi tidak sama dengan password baru.";
    setErrors(e);
    setFormError(null);
    if (Object.keys(e).length > 0) {
      setTimeout(() => document.querySelector<HTMLElement>(`#${id} [aria-invalid='true']`)?.focus(), 0);
      return;
    }
    change.mutate(
      { currentPassword: current, newPassword: next },
      {
        onSuccess: () => {
          setCurrent("");
          setNext("");
          setConfirm("");
          toast.success("Password diganti. Perangkat lain otomatis keluar.");
          onDone?.();
        },
        onError: (err) => {
          if (err instanceof ApiError && err.code === "CURRENT_PASSWORD_WRONG") setErrors({ currentPassword: "Password saat ini salah." });
          else if (err instanceof ApiError && err.errors) {
            setErrors({ currentPassword: err.errors.currentPassword?.[0], newPassword: err.errors.newPassword?.[0] });
            setFormError(describeError(err));
          } else setFormError(describeError(err));
        },
      },
    );
  }

  return (
    <form id={id} onSubmit={onSubmit} noValidate className="space-y-4">
      {formError ? (
        <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
          {formError}
        </div>
      ) : null}
      <Field label="Password saat ini" error={errors.currentPassword}>
        {(p) => <Input {...p} type="password" autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />}
      </Field>
      <Field label="Password baru" error={errors.newPassword} hint="Minimal 10 karakter.">
        {(p) => <Input {...p} type="password" autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} />}
      </Field>
      <Field label="Ulangi password baru" error={errors.confirm}>
        {(p) => <Input {...p} type="password" autoComplete="new-password" value={confirm} onChange={(e) => setConfirm(e.target.value)} />}
      </Field>
      <Button type="submit" disabled={change.isPending}>
        {change.isPending ? "Menyimpan…" : "Ganti password"}
      </Button>
    </form>
  );
}

export function ChangePasswordForm() {
  return (
    <Card index={3} aria-labelledby="pw-title">
      <h2 id="pw-title" className="text-base font-semibold">
        Ganti password
      </h2>
      <p className="mb-4 text-sm text-muted">Setelah diganti, semua perangkat lain harus masuk ulang.</p>
      <ChangePasswordFields id="ganti-password" />
    </Card>
  );
}
