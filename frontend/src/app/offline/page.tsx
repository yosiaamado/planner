import type { Metadata } from "next";

export const metadata: Metadata = { title: "Offline" };

export default function OfflinePage() {
  return (
    <main className="mx-auto flex min-h-dvh max-w-sm flex-col items-center justify-center gap-4 px-6 text-center">
      <h1 className="text-2xl font-semibold">Anda sedang offline</h1>
      <p className="text-muted">Halaman ini belum tersimpan di perangkat. Sambungkan internet, lalu coba lagi. Halaman yang pernah dibuka tetap bisa dibaca.</p>
      {/* eslint-disable-next-line @next/next/no-html-link-for-pages -- full reload re-checks connectivity */}
      <a href="/" className="inline-flex min-h-11 items-center rounded-lg bg-accent px-5 font-semibold text-accent-fg">
        Coba lagi
      </a>
    </main>
  );
}
