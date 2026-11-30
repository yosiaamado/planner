import type { Metadata } from "next";
import { Suspense } from "react";
import { RencanaView } from "@/components/rencana/rencana-view";

export const metadata: Metadata = { title: "Rencana" };

export default function RencanaPage() {
  return (
    <Suspense fallback={null}>
      <RencanaView />
    </Suspense>
  );
}
