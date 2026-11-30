"use client";

import { ArrowLeft, Download, FileJson, FileSpreadsheet, FileText, WifiOff } from "lucide-react";
import Link from "next/link";
import { useState, useSyncExternalStore } from "react";
import { Field, Input, Select } from "@/components/ui/field";
import { BACKUP_URL, csvUrl, workbookUrl } from "@/lib/api/export";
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

function DownloadLink({ href, online, children }: { href: string; online: boolean; children: React.ReactNode }) {
  return (
    <a
      href={online ? href : undefined}
      download
      aria-disabled={!online}
      className={cn(
        "inline-flex min-h-11 w-full items-center justify-center gap-2 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg transition-[filter] duration-150 hover:brightness-110 sm:w-auto",
        !online && "pointer-events-none opacity-50",
      )}
    >
      <Download className="size-4" aria-hidden />
      {children}
    </a>
  );
}

function ExportCard({ icon: Icon, title, description, children }: { icon: typeof FileText; title: string; description: string; children: React.ReactNode }) {
  return (
    <section aria-label={title} className="rounded-2xl border border-border bg-surface p-5">
      <div className="flex items-start gap-4">
        <span className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-accent-soft text-accent-text">
          <Icon className="size-5" aria-hidden />
        </span>
        <div className="min-w-0">
          <h2 className="text-base font-semibold">{title}</h2>
          <p className="mt-0.5 text-sm text-muted">{description}</p>
        </div>
      </div>
      <div className="mt-4 space-y-4">{children}</div>
    </section>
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
  const rangeError = !fromOk || !toOk ? "Isi bulan dengan format YYYY-MM, misalnya 2026-12." : from && to && from > to ? "Bulan awal tidak boleh setelah bulan akhir." : undefined;

  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <header className="space-y-2">
        <Link href="/pengaturan" className="-ml-2 inline-flex min-h-11 items-center gap-2 rounded-lg px-2 text-sm font-medium text-muted hover:text-text">
          <ArrowLeft className="size-4" aria-hidden />
          Pengaturan
        </Link>
        <h1 className="text-2xl font-semibold">Export data</h1>
        <p className="text-sm text-muted">Unduh data Anda sebagai berkas. Semua platform, termasuk yang diarsipkan, ikut diekspor.</p>
      </header>

      {!online ? (
        <p role="status" className="flex items-center gap-3 rounded-2xl bg-warning-soft px-4 py-3 text-sm font-medium text-warning">
          <WifiOff className="size-5 shrink-0" aria-hidden />
          Anda sedang offline. Export butuh koneksi internet.
        </p>
      ) : null}

      <ExportCard icon={FileText} title="Transaksi (CSV)" description="Semua transaksi, bisa dibuka di Excel atau Google Sheets. Kosongkan bulan untuk mengekspor semuanya.">
        <div className="grid grid-cols-2 gap-3">
          <Field label="Dari bulan anggaran" error={rangeError}>
            {(p) => <Input {...p} type="month" value={from} placeholder="YYYY-MM" onChange={(e) => setFrom(e.target.value)} />}
          </Field>
          <Field label="Sampai bulan anggaran">{(p) => <Input {...p} type="month" value={to} placeholder="YYYY-MM" onChange={(e) => setTo(e.target.value)} />}</Field>
        </div>
        <DownloadLink href={csvUrl(from || undefined, to || undefined)} online={online && rangeOk}>
          Unduh CSV
        </DownloadLink>
      </ExportCard>

      <ExportCard icon={FileSpreadsheet} title="Summary dan Rencana (Excel)" description="Dua lembar: Summary per bulan dan Rencana per platform, dari bulan awal sampai akhir proyeksi.">
        <Field label="Mode perhitungan">
          {(p) => (
            <Select {...p} value={mode} onChange={(e) => setMode(e.target.value as Mode)}>
              {(Object.keys(MODE_LABEL) as Mode[]).map((m) => (
                <option key={m} value={m}>
                  {MODE_LABEL[m]}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <DownloadLink href={workbookUrl(mode)} online={online}>
          Unduh Excel
        </DownloadLink>
      </ExportCard>

      <ExportCard icon={FileJson} title="Cadangan lengkap (JSON)" description="Semua data: pengaturan, platform, rencana, pinjaman, transaksi, dan skenario. Dipulihkan lewat perintah seed di server, bukan dari aplikasi ini.">
        <DownloadLink href={BACKUP_URL} online={online}>
          Unduh cadangan
        </DownloadLink>
      </ExportCard>
    </div>
  );
}
