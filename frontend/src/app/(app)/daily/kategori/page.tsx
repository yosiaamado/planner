import type { Metadata } from "next";
import { Suspense } from "react";
import { KategoriView } from "@/components/daily/kategori-view";

export const metadata: Metadata = { title: "Kategori Daily" };

export default function DailyKategoriPage() {
  return (
    <Suspense fallback={null}>
      <KategoriView />
    </Suspense>
  );
}
