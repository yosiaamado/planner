import type { Metadata } from "next";
import { SimulationView } from "@/components/simulation/simulation-view";

export const metadata: Metadata = { title: "Simulasi" };

export default function SimulasiPage() {
  return <SimulationView />;
}
