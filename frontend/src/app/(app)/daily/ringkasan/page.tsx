import type { Metadata } from "next";
import { Suspense } from "react";
import { RingkasanView } from "@/components/daily/ringkasan-view";

export const metadata: Metadata = { title: "Ringkasan Daily" };

export default function DailyRingkasanPage() {
  return (
    <Suspense fallback={null}>
      <RingkasanView />
    </Suspense>
  );
}
