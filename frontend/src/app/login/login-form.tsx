"use client";

import { useQueryClient } from "@tanstack/react-query";
import { Eye, EyeOff } from "lucide-react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Field, Input } from "@/components/ui/field";
import { useLogin } from "@/lib/api/auth";
import { ApiError, describeError } from "@/lib/api/errors";
import { queryKeys } from "@/lib/api/query-keys";

function safeNext(next: string | null): string {
  if (!next) return "/";
  try {
    const u = new URL(next, window.location.origin);
    if (u.origin !== window.location.origin) return "/";
    const result = u.pathname + u.search + u.hash;
    // Dot segments ("/.//evil") normalise to a protocol-relative "//evil": reject anything
    // that does not start with exactly one slash followed by a non-slash character.
    return /^\/(?![/\\])/.test(result) ? result : "/";
  } catch {
    return "/";
  }
}

export function LoginForm() {
  const router = useRouter();
  const params = useSearchParams();
  const qc = useQueryClient();
  const login = useLogin();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [show, setShow] = useState(false);

  function onSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (login.isPending) return;
    login.mutate(
      { email: email.trim(), password },
      {
        onSuccess: (res) => {
          qc.clear();
          qc.setQueryData(queryKeys.me, { user: res.user, sessionId: "" });
          router.replace(safeNext(params.get("next")));
        },
      },
    );
  }

  const error = login.error;
  const fieldErrors = error instanceof ApiError ? error.errors : undefined;

  return (
    <>
      <form onSubmit={onSubmit} noValidate className="space-y-4 rounded-3xl border border-border bg-surface p-6 shadow-card">
        {error ? (
          <div role="alert" className="rounded-lg bg-danger-soft px-3 py-2.5 text-sm font-medium text-danger">
            {describeError(error)}
          </div>
        ) : null}
        <Field label="Email" error={fieldErrors?.email?.[0]}>
          {(p) => (
            <Input {...p} type="email" name="email" autoComplete="username" inputMode="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
          )}
        </Field>
        <Field label="Password" error={fieldErrors?.password?.[0]}>
          {(p) => (
            <div className="relative">
              <Input {...p} type={show ? "text" : "password"} name="password" autoComplete="current-password" required className="pr-12" value={password} onChange={(e) => setPassword(e.target.value)} />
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
        <Button type="submit" className="w-full" disabled={login.isPending || !email || !password}>
          {login.isPending ? "Memproses…" : "Masuk"}
        </Button>
      </form>
      <p className="mt-6 text-center text-sm text-muted">
        Belum punya akun?{" "}
        <Link href="/daftar" className="font-medium text-accent underline-offset-2 hover:underline">Daftar</Link>
      </p>
    </>
  );
}
