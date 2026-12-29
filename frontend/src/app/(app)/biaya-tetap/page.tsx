import type { Metadata } from "next";
import { FixedCostList } from "@/components/fixed-cost/fixed-cost-list";

export const metadata: Metadata = { title: "Biaya tetap" };

export default function FixedCostPage() {
  return <FixedCostList />;
}
