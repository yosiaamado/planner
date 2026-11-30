import type { Metadata } from "next";
import { PlatformList } from "@/components/platform/platform-list";

export const metadata: Metadata = { title: "Platform" };

export default function PlatformPage() {
  return <PlatformList />;
}
