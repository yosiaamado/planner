"use client";

import {
  ArrowLeft,
  Download,
  FileJson,
  FileSpreadsheet,
  FileText,
  WifiOff,
} from "lucide-react";
import Link from "next/link";
import { useState, useSyncExternalStore } from "react";
import { Card } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import { Field } from "@/components/ui/field";
import { MonthPicker } from "@/components/ui/month-picker";
import { Select } from "@/components/ui/select";
import { BACKUP_URL, balanceAdjustmentsCsvUrl, csvUrl, workbookUrl } from "@/lib/api/export";
import { MODE_LABEL } from "@/lib/api/summary";
import type { Mode } from "@/lib/api/types";
import { cn } from "@/lib/utils";

const MONTH_RE = /^\d{4}-(0[1-9]|1[0-2])$/;

function subscribe(cb: () => void) {
  window.addEventListener("online", cb);
  window.addEventListener("offline", cb);
  return () => {
    window.removeEventListener("online", cb);
    window.removeEventListener("offline", cb);
  };
}

function useOnline() {
  return useSyncExternalStore(
    subscribe,
    () => navigator.onLine,
    () => true,
  );
}

function DownloadLink({
  href,
  online,
  variant = "primary",
  children,
}: {
  href: string;
  online: boolean;
  variant?: "primary" | "secondary";
  children: React.ReactNode;
}) {
  return (
    <a
      href={online ? href : undefined}
      download
      aria-disabled={!online}
      className={cn(
        "inline-flex min-h-11 w-full items-center justify-center gap-2 rounded-xl px-4 text-sm font-semibold transition-[filter,transform] duration-150 hover:brightness-110 active:scale-[0.97] sm:w-auto",
        variant === "primary"
          ? "bg-accent text-accent-fg shadow-[0_6px_20px_-8px_var(--accent)]"
          : "border border-border-strong bg-surface-2 text-text",
        !online && "pointer-events-none opacity-50",
      )}
    >
      <Download className="size-4" aria-hidden />
      {children}
    </a>
  );
}

function ExportCard({
  icon: Icon,
  title,
  description,
  index,
  className,
  children,
}: {
  icon: typeof FileText;
  title: string;
  description: string;
  index: number;
  className?: string;
  children: React.ReactNode;
}) {
  return (
    <Card
      aria-label={title}
      index={index}
      className={cn("flex flex-col", className)}
    >
      <span className="flex size-11 items-center justify-center rounded-2xl bg-accent-soft text-accent-text">
        <Icon className="size-5" aria-hidden />
      </span>
      <h2 className="mt-4 text-base font-semibold tracking-tight">{title}</h2>
      <p className="mt-1 text-sm text-muted">{description}</p>
      <div className="mt-5 space-y-4 lg:mt-auto lg:pt-5">{children}</div>
    </Card>
  );
}

export function ExportView() {
  const online = useOnline();
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [mode, setMode] = useState<Mode>("proyeksi");

  const fromOk = !from || MONTH_RE.test(from);
  const toOk = !to || MONTH_RE.test(to);
  const rangeOk = fromOk && toOk && !(from && to && from > to);
  const rangeError =
    !fromOk || !toOk
      ? "Isi bulan dengan format YYYY-MM, misalnya 2026-12."
      : from && to && from > to
        ? "Bulan awal tidak boleh setelah bulan akhir."
        : undefined;

  return (
    <div className="mx-auto max-w-5xl space-y-3 lg:space-y-4">
      <div className="space-y-2">
        <Link
          href="/pengaturan"
          className="-ml-2 inline-flex min-h-11 items-center gap-2 rounded-full px-3 text-sm font-medium text-muted transition-colors duration-150 hover:bg-surface-2 hover:text-text"
        >
          <ArrowLeft className="size-4" aria-hidden />
          Pengaturan
        </Link>
        <PageHeader
          title="Export data"
          description="Unduh data Anda sebagai berkas. Semua platform, termasuk yang diarsipkan, ikut diekspor."
        />
      </div>

      {!online ? (
        <p
          role="status"
          className="flex items-center gap-3 rounded-3xl bg-warning-soft px-5 py-4 text-sm font-medium text-warning"
        >
          <WifiOff className="size-5 shrink-0" aria-hidden />
          Anda sedang offline. Export butuh koneksi internet.
        </p>
      ) : null}

      <div className="grid gap-3 lg:grid-cols-2 lg:gap-4">
        <ExportCard
          index={0}
          className="lg:col-span-2"
          icon={FileText}
          title="Transaksi (CSV)"
          description="Semua transaksi, bisa dibuka di Excel atau Google Sheets. Kosongkan bulan untuk mengekspor semuanya. Penyesuaian saldo diunduh terpisah."
        >
          <div className="grid grid-cols-2 gap-3">
            <Field label="Dari bulan anggaran" error={rangeError}>
              {(p) => (
                <MonthPicker {...p} value={from || null} onValueChange={setFrom} clearable onClear={() => setFrom("")} placeholder="Semua" />
              )}
            </Field>
            <Field label="Sampai bulan anggaran">
              {(p) => (
                <MonthPicker {...p} value={to || null} onValueChange={setTo} clearable onClear={() => setTo("")} placeholder="Semua" />
              )}
            </Field>
          </div>
          <DownloadLink
            href={csvUrl(from || undefined, to || undefined)}
            online={online && rangeOk}
          >
            Unduh CSV
          </DownloadLink>
          <DownloadLink
            href={balanceAdjustmentsCsvUrl(from || undefined, to || undefined)}
            online={online && rangeOk}
            variant="secondary"
          >
            Unduh CSV penyesuaian saldo
          </DownloadLink>
        </ExportCard>

        <ExportCard
          index={1}
          icon={FileSpreadsheet}
          title="Summary dan Rencana (Excel)"
          description="Dua lembar: Summary per bulan dan Rencana per platform, dari bulan awal sampai akhir proyeksi."
        >
          <Field label="Mode perhitungan">
            {(p) => (
              <Select {...p} value={mode} onValueChange={(v) => setMode(v as Mode)} options={(Object.keys(MODE_LABEL) as Mode[]).map((m) => ({ value: m, label: MODE_LABEL[m] }))} />
            )}
          </Field>
          <DownloadLink href={workbookUrl(mode)} online={online}>
            Unduh Excel
          </DownloadLink>
        </ExportCard>

        <ExportCard
          index={2}
          icon={FileJson}
          title="Cadangan lengkap (JSON)"
          description="Semua data: pengaturan, platform, rencana, pinjaman, transaksi, dan skenario. Dipulihkan lewat perintah seed di server, bukan dari aplikasi ini."
        >
          <DownloadLink href={BACKUP_URL} online={online}>
            Unduh cadangan
          </DownloadLink>
        </ExportCard>
      </div>
    </div>
  );
}
