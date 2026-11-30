import type { Metadata } from "next";
import { LoanDetail } from "@/components/loans/loan-detail";

export const metadata: Metadata = { title: "Detail pinjaman" };

export default async function PinjamanDetailPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <LoanDetail id={id} />;
}
