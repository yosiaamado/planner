import type { Metadata } from "next";
import { JoinPlanDetailView } from "@/components/join-plan/join-plan-detail";

export const metadata: Metadata = { title: "Detail Join Plan" };

export default async function JoinPlanDetailPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <JoinPlanDetailView id={id} />;
}
