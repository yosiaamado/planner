import type { Metadata } from "next";
import { GabungView } from "@/components/join-plan/gabung-view";

export const metadata: Metadata = { title: "Gabung Join Plan" };

export default async function GabungPage({ params }: { params: Promise<{ kode: string }> }) {
  const { kode } = await params;
  return <GabungView kode={kode} />;
}
