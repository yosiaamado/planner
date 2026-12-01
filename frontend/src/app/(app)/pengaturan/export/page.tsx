import type { Metadata } from "next";
import { ExportMarkdownCard } from "@/components/export/export-markdown-card";
import { ExportView } from "@/components/export/export-view";

export const metadata: Metadata = { title: "Export data" };

export default function ExportPage() {
  return (
    <>
      <ExportView />
      <div className="mx-auto mt-3 max-w-5xl lg:mt-4">
        <ExportMarkdownCard />
      </div>
    </>
  );
}
