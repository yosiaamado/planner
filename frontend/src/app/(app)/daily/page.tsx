import type { Metadata } from "next";
import { Suspense } from "react";
import { DailyHome } from "@/components/daily/daily-home";

export const metadata: Metadata = { title: "Daily Budget" };

export default function DailyPage() {
  return (
    <Suspense fallback={null}>
      <DailyHome />
    </Suspense>
  );
}
