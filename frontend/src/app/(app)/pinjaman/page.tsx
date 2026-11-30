import type { Metadata } from "next";
import { LoanList } from "@/components/loans/loan-list";

export const metadata: Metadata = { title: "Pinjaman" };

export default function PinjamanPage() {
  return <LoanList />;
}
