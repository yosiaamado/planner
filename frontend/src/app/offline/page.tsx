import type { Metadata } from "next";
import { WifiOff } from "lucide-react";
import { AmbientGlow } from "@/components/page/ambient-glow";
import { Card } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";

export const metadata: Metadata = { title: "Offline" };

export default function OfflinePage() {
  return (
    <main className="relative isolate flex min-h-dvh items-center justify-center overflow-hidden px-4">
      <AmbientGlow />
      <Card as="div" index={0} className="flex max-w-sm flex-col items-center gap-4 p-8 text-center">
        <span aria-hidden className="flex size-14 items-center justify-center rounded-full bg-accent-soft text-accent-text">
          <WifiOff className="size-6" />
        </span>
        <PageHeader
          className="justify-center text-center"
          title="Anda sedang offline"
          description="Halaman ini belum tersimpan di perangkat. Sambungkan internet, lalu coba lagi. Halaman yang pernah dibuka tetap bisa dibaca."
        />
        {/* eslint-disable-next-line @next/next/no-html-link-for-pages -- full reload re-checks connectivity */}
        <a href="/" className="inline-flex min-h-11 items-center rounded-xl bg-accent px-5 text-sm font-semibold text-accent-fg shadow-[0_6px_20px_-8px_var(--accent)] hover:brightness-110">
          Coba lagi
        </a>
      </Card>
    </main>
  );
}
