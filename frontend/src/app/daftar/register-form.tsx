"use client";

import { useQueryClient } from "@tanstack/react-query";
import { Eye, EyeOff } from "lucide-react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Field, Input } from "@/components/ui/field";
import { useRegister } from "@/lib/api/auth";
import { ApiError, describeError } from "@/lib/api/errors";
import { queryKeys } from "@/lib/api/query-keys";
import { safeNext, withNext } from "@/lib/safe-next";

export function RegisterForm() {
  const router = useRouter();
  const next = useSearchParams().get("next");
  const qc = useQueryClient();
  const register = useRegister();
  const [name, setName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [website, setWebsite] = useState("");
  const [show, setShow] = useState(false);

  function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (register.isPending) return;
    const trimmedName = name.trim();
    register.mutate(
      { email: email.trim(), password, ...(trimmedName ? { name: trimmedName } : {}), website },
      {
        onSuccess: (res) => {
          qc.clear();
          qc.setQueryData(queryKeys.me, { user: res.user, sessionId: "" });
          router.replace(safeNext(next));
        },
      },
    );
  }

  const error = register.error;
  const fieldErrors = error instanceof ApiError ? error.errors : undefined;
  const hasFieldErrors = !!fieldErrors && Object.keys(fieldErrors).length > 0;
  const emailTaken = error instanceof ApiError && error.code === "EMAIL_TAKEN";

  return (
    <>
      <form onSubmit={onSubmit} noValidate className="space-y-4 rounded-3xl border border-border bg-surface p-6 shadow-card">
        {error && !hasFieldErrors ? (
          <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
            {describeError(error)}
            {emailTaken ? (
              <>
                {" "}
                <Link href={withNext("/login", next)} className="underline underline-offset-2">Masuk di sini</Link>
              </>
            ) : null}
          </div>
        ) : null}
        <Field label="Nama (opsional)" error={fieldErrors?.name?.[0]}>
          {(p) => (
            <Input {...p} type="text" name="name" autoComplete="name" maxLength={100} value={name} onChange={(e) => setName(e.target.value)} />
          )}
        </Field>
        <Field label="Email" error={fieldErrors?.email?.[0]}>
          {(p) => (
            <Input {...p} type="email" name="email" autoComplete="email" inputMode="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
          )}
        </Field>
        <Field label="Password" hint="Minimal 10 karakter." error={fieldErrors?.password?.[0]}>
          {(p) => (
            <div className="relative">
              <Input {...p} type={show ? "text" : "password"} name="password" autoComplete="new-password" required className="pr-12" value={password} onChange={(e) => setPassword(e.target.value)} />
              <button
                type="button"
                onClick={() => setShow((s) => !s)}
                aria-label={show ? "Sembunyikan password" : "Tampilkan password"}
                aria-pressed={show}
                className="absolute inset-y-0 right-0 inline-flex w-11 items-center justify-center text-muted hover:text-text"
              >
                {show ? <EyeOff className="size-5" aria-hidden /> : <Eye className="size-5" aria-hidden />}
              </button>
            </div>
          )}
        </Field>
        <div aria-hidden="true" className="pointer-events-none absolute -left-[9999px] size-px overflow-hidden opacity-0">
          <label>
            Jangan diisi
            <input type="text" name="website" tabIndex={-1} autoComplete="off" value={website} onChange={(e) => setWebsite(e.target.value)} />
          </label>
        </div>
        <Button type="submit" className="w-full" disabled={register.isPending || !email || !password}>
          {register.isPending ? "Memproses…" : "Daftar"}
        </Button>
      </form>
      <p className="mt-6 text-center text-sm text-muted">
        Sudah punya akun?{" "}
        <Link href={withNext("/login", next)} className="font-medium text-accent underline-offset-2 hover:underline">Masuk</Link>
      </p>
    </>
  );
}
