import type { Metadata } from "next";
import { ChevronRight, Download } from "lucide-react";
import Link from "next/link";
import { PageHeader } from "@/components/ui/page-header";
import { ChangePasswordForm } from "@/components/settings/change-password-form";
import { DailyLinksForm } from "@/components/settings/daily-links-form";
import { DevicesList } from "@/components/settings/devices-list";
import { SettingsForm } from "@/components/settings/settings-form";
import { LogoutButton } from "@/components/shell/logout-button";
import { Card, CardHeader } from "@/components/ui/card";
import { ThemeToggle } from "@/components/ui/theme-toggle";

export const metadata: Metadata = { title: "Pengaturan" };

export default function PengaturanPage() {
  return (
    <div className="mx-auto max-w-5xl space-y-4 lg:space-y-6">
      <PageHeader title="Pengaturan" eyebrow="Akun dan preferensi" description="Dasar perhitungan, tampilan, dan keamanan akun." />
      <SettingsForm />
      <DailyLinksForm />
      <div className="grid gap-4 lg:grid-cols-2">
        <Card index={2} aria-labelledby="tema-title">
          <CardHeader title="Tampilan" titleId="tema-title" />
          <p className="mb-4 text-sm text-muted">Sistem mengikuti pengaturan terang atau gelap di perangkat Anda.</p>
          <ThemeToggle />
          {/* Di HP top bar tidak memuat tombol keluar; ini satu-satunya jalan keluar di mode Daily. */}
          <div className="mt-5 border-t border-border pt-4 sm:hidden">
            <LogoutButton />
          </div>
        </Card>
        <Link
          href="/pengaturan/export"
          className="anim-rise flex min-h-24 items-center gap-4 rounded-3xl border border-border bg-surface px-5 py-4 shadow-card transition-colors hover:bg-surface-2"
          style={{ "--i": 2 } as React.CSSProperties}
        >
          <span className="flex size-11 shrink-0 items-center justify-center rounded-full bg-accent-soft text-accent-text">
            <Download className="size-5" aria-hidden />
          </span>
          <span className="min-w-0 flex-1">
            <span className="block font-medium">Ekspor dan cadangan</span>
            <span className="block text-sm text-muted">Unduh transaksi, workbook, atau cadangan data.</span>
          </span>
          <ChevronRight className="size-5 shrink-0 text-muted" aria-hidden />
        </Link>
      </div>
      <div className="grid items-start gap-4 lg:grid-cols-2">
        <ChangePasswordForm />
        <DevicesList />
      </div>
    </div>
  );
}
