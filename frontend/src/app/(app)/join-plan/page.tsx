import type { Metadata } from "next";
import { JoinPlanListView } from "@/components/join-plan/join-plan-list";

export const metadata: Metadata = { title: "Join Plan" };

export default function JoinPlanPage() {
  return <JoinPlanListView />;
}
