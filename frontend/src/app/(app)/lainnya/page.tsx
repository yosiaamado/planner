import type { Metadata } from "next";
import { ChevronRight } from "lucide-react";
import Link from "next/link";
import { MORE_NAV } from "@/components/shell/nav-items";
import { LogoutButton } from "@/components/shell/logout-button";

export const metadata: Metadata = { title: "Lainnya" };

export default function LainnyaPage() {
  return (
    <div className="mx-auto max-w-xl space-y-6">
      <h1 className="text-2xl font-semibold">Lainnya</h1>
      <ul className="divide-y divide-border overflow-hidden rounded-2xl border border-border bg-surface">
        {MORE_NAV.map((item) => (
          <li key={item.href}>
            <Link href={item.href} className="flex min-h-16 items-center gap-4 px-4 py-3 transition-colors hover:bg-surface-2">
              <span className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-accent-soft text-accent-text">
                <item.icon className="size-5" aria-hidden />
              </span>
              <span className="min-w-0 flex-1">
                <span className="block font-medium">{item.label}</span>
                <span className="block truncate text-sm text-muted">{item.description}</span>
              </span>
              <ChevronRight className="size-5 shrink-0 text-muted" aria-hidden />
            </Link>
          </li>
        ))}
      </ul>
      <LogoutButton />
    </div>
  );
}
