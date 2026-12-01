import { ArrowDownRight, ArrowUpRight } from "lucide-react";
import type { BillStatus, MonthStatus } from "@/lib/api/types";
import { BILL_STATUS_LABEL } from "@/lib/api/bills";
import { cn } from "@/lib/utils";

export type Tone = "neutral" | "accent" | "success" | "warning" | "danger";

const TONES: Record<Tone, string> = {
  neutral: "bg-surface-2 text-muted",
  accent: "bg-accent-soft text-accent-text",
  success: "bg-success-soft text-success",
  warning: "bg-warning-soft text-warning",
  danger: "bg-danger-soft text-danger",
};

export function Badge({
  tone = "neutral",
  trend,
  className,
  children,
}: {
  tone?: Tone;
  trend?: "up" | "down";
  className?: string;
  children: React.ReactNode;
}) {
  const Arrow = trend === "up" ? ArrowUpRight : trend === "down" ? ArrowDownRight : null;
  return (
    <span className={cn("inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-semibold tabular-nums", TONES[tone], className)}>
      {Arrow ? <Arrow className="size-3.5" aria-hidden /> : null}
      {children}
    </span>
  );
}

const MONTH_STATUS: Record<MonthStatus, { tone: Tone; label: string }> = {
  aman: { tone: "success", label: "Aman" },
  di_bawah_buffer: { tone: "warning", label: "Di bawah buffer" },
  minus: { tone: "danger", label: "MINUS" },
};

export const monthStatusLabel = (status: MonthStatus) => MONTH_STATUS[status].label;

export function MonthStatusBadge({ status }: { status: MonthStatus }) {
  const s = MONTH_STATUS[status];
  return <Badge tone={s.tone}>{s.label}</Badge>;
}

const BILL_TONE: Record<BillStatus, Tone> = {
  belum_bayar: "neutral",
  sebagian: "warning",
  lunas: "success",
  lebih_bayar: "success",
  tanpa_rencana: "neutral",
};

export function BillStatusBadge({ status }: { status: BillStatus }) {
  return <Badge tone={BILL_TONE[status]}>{BILL_STATUS_LABEL[status]}</Badge>;
}
