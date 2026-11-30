import type { Metadata } from "next";
import { ChevronRight, Download } from "lucide-react";
import Link from "next/link";
import { ChangePasswordForm } from "@/components/settings/change-password-form";
import { DevicesList } from "@/components/settings/devices-list";
import { SettingsForm } from "@/components/settings/settings-form";

export const metadata: Metadata = { title: "Pengaturan" };

export default function PengaturanPage() {
  return (
    <div className="mx-auto max-w-3xl space-y-4">
      <h1 className="text-2xl font-semibold">Pengaturan</h1>
      <SettingsForm />
      <Link href="/pengaturan/export" className="flex min-h-16 items-center gap-4 rounded-2xl border border-border bg-surface px-5 py-3 transition-colors hover:bg-surface-2">
        <span className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-accent-soft text-accent-text">
          <Download className="size-5" aria-hidden />
        </span>
        <span className="min-w-0 flex-1">
          <span className="block font-medium">Ekspor dan cadangan</span>
          <span className="block text-sm text-muted">Unduh transaksi, workbook, atau cadangan data.</span>
        </span>
        <ChevronRight className="size-5 shrink-0 text-muted" aria-hidden />
      </Link>
      <ChangePasswordForm />
      <DevicesList />
    </div>
  );
}
