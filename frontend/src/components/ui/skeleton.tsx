import { cn } from "@/lib/utils";

export function Skeleton({ className }: { className?: string }) {
  return <div aria-hidden className={cn("anim-skeleton rounded-xl bg-surface-2", className)} />;
}
