import type { Metadata } from "next";
import { ExportView } from "@/components/export/export-view";

export const metadata: Metadata = { title: "Export data" };

export default function ExportPage() {
  return <ExportView />;
}
