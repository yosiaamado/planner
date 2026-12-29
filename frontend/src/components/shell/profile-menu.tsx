"use client";

import * as Popover from "@radix-ui/react-popover";
import { useQueryClient } from "@tanstack/react-query";
import { KeyRound, LogOut, Settings, UserRound } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { ChangePasswordFields } from "@/components/settings/change-password-form";
import { Sheet } from "@/components/ui/sheet";
import { Skeleton } from "@/components/ui/skeleton";
import { useMe } from "@/lib/api/auth";
import { useLogout } from "./logout-button";

const ITEM = "flex min-h-11 w-full items-center gap-3 rounded-xl px-3 text-left text-sm font-medium transition-colors hover:bg-surface-2 disabled:opacity-60";

export function ProfileMenu() {
  const router = useRouter();
  const qc = useQueryClient();
  const me = useMe();
  const { pending, onLogout } = useLogout(router, qc);
  const [open, setOpen] = useState(false);
  const [changing, setChanging] = useState(false);
  const user = me.data?.user;
  const name = user?.name.trim() ?? "";
  const initial = (name || user?.email || "").charAt(0).toUpperCase();

  return (
    <>
      <Popover.Root open={open} onOpenChange={setOpen}>
        <Popover.Trigger asChild>
          <button
            type="button"
            aria-label="Profil"
            className="inline-flex size-11 shrink-0 items-center justify-center rounded-full bg-accent-soft text-sm font-semibold text-accent-text transition-[filter] hover:brightness-110"
          >
            {initial ? <span aria-hidden>{initial}</span> : <UserRound className="size-5" aria-hidden />}
          </button>
        </Popover.Trigger>
        <Popover.Portal>
          <Popover.Content
            aria-label="Profil"
            align="end"
            sideOffset={8}
            collisionPadding={8}
            className="anim-overlay z-50 w-[min(18rem,calc(100vw-1rem))] rounded-2xl border border-border-strong bg-surface p-2 text-text shadow-xl"
          >
            <div className="border-b border-border px-3 pb-3 pt-2">
              {user ? (
                <>
                  {name ? <p className="truncate text-sm font-semibold">{name}</p> : null}
                  <p className="break-all text-sm text-muted">{user.email}</p>
                </>
              ) : me.isError ? (
                <p className="text-sm text-muted">Data akun belum bisa dimuat.</p>
              ) : (
                <Skeleton className="h-10 rounded-lg" />
              )}
            </div>
            <div className="pt-2">
              <button
                type="button"
                className={ITEM}
                onClick={() => {
                  setOpen(false);
                  setChanging(true);
                }}
              >
                <KeyRound className="size-4 text-muted" aria-hidden />
                Ganti password
              </button>
              <button
                type="button"
                className={ITEM}
                onClick={() => {
                  setOpen(false);
                  router.push("/pengaturan");
                }}
              >
                <Settings className="size-4 text-muted" aria-hidden />
                Pengaturan
              </button>
              <button type="button" className={ITEM} disabled={pending} onClick={onLogout}>
                <LogOut className="size-4 text-muted" aria-hidden />
                {pending ? "Keluar…" : "Keluar dari perangkat ini"}
              </button>
            </div>
          </Popover.Content>
        </Popover.Portal>
      </Popover.Root>
      <Sheet open={changing} onOpenChange={setChanging} title="Ganti password" description="Setelah diganti, semua perangkat lain harus masuk ulang.">
        <ChangePasswordFields id="profil-ganti-password" onDone={() => setChanging(false)} />
      </Sheet>
    </>
  );
}
