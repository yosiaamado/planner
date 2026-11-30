import { formatRupiah } from "@/lib/format";
import { cn } from "@/lib/utils";

export function Money({ value, className, signed }: { value: number; className?: string; signed?: boolean }) {
  const text = signed && value > 0 ? `+${formatRupiah(value)}` : formatRupiah(value);
  return <span className={cn("tabular-nums", value < 0 && "text-danger", className)}>{text}</span>;
}
