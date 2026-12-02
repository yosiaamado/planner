"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Field, Input } from "@/components/ui/field";

export function JoinPlanCodeField() {
  const router = useRouter();
  const [kode, setKode] = useState("");

  function submit(ev: React.FormEvent) {
    ev.preventDefault();
    if (!kode) return;
    router.push(`/gabung/${encodeURIComponent(kode)}`);
  }

  return (
    <form onSubmit={submit} noValidate className="flex items-end gap-3 rounded-2xl border border-border bg-surface p-4 shadow-card">
      <div className="min-w-0 flex-1">
        <Field label="Punya kode undangan?">
          {(p) => (
            <Input
              {...p}
              maxLength={6}
              autoComplete="off"
              autoCapitalize="characters"
              spellCheck={false}
              placeholder="Contoh: K7MPQ2"
              className="font-mono uppercase tracking-widest"
              value={kode}
              onChange={(e) => setKode(e.target.value.toUpperCase().replace(/[^A-Z0-9]/g, ""))}
            />
          )}
        </Field>
      </div>
      <Button type="submit" variant="secondary" disabled={!kode}>
        Buka
      </Button>
    </form>
  );
}
