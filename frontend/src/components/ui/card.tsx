import { ArrowUpRight } from "lucide-react";
import { iconButtonClass, IconLink } from "./icon-button";
import { cn } from "@/lib/utils";

type Tone = "default" | "flat" | "insight";

const TONES: Record<Tone, string> = {
  default: "border-border bg-surface shadow-card",
  flat: "border-border bg-surface-2",
  insight: "insight-surface border-white/10 text-white",
};

export function Card({
  as: Tag = "section",
  tone = "default",
  index,
  className,
  style,
  ...props
}: React.HTMLAttributes<HTMLElement> & { as?: "section" | "div" | "article"; tone?: Tone; index?: number }) {
  return (
    <Tag
      className={cn("relative rounded-3xl border p-5 sm:p-6", TONES[tone], index !== undefined && "anim-rise", className)}
      style={index !== undefined ? ({ "--i": index, ...style } as React.CSSProperties) : style}
      {...props}
    />
  );
}

export function CardHeader({
  title,
  titleId,
  eyebrow,
  description,
  action,
  className,
}: {
  title: string;
  titleId?: string;
  eyebrow?: string;
  /** A full sentence that explains the card. Short context (a month, a count) goes in `eyebrow`. */
  description?: string;
  action?: React.ReactNode;
  className?: string;
}) {
  return (
    <div className={cn("mb-4 flex items-start justify-between gap-3", className)}>
      <div className="min-w-0">
        {eyebrow ? <p className="text-xs font-medium text-muted">{eyebrow}</p> : null}
        <h2 id={titleId} className="text-base font-semibold tracking-tight">
          {title}
        </h2>
        {description ? <p className="mt-1 max-w-2xl text-sm text-muted">{description}</p> : null}
      </div>
      {action}
    </div>
  );
}

export function CardAction({ href, label, onClick }: { href?: string; label: string; onClick?: () => void }) {
  if (href) {
    return (
      <IconLink href={href} label={label} size="sm">
        <ArrowUpRight className="size-4" aria-hidden />
      </IconLink>
    );
  }
  return (
    <button type="button" aria-label={label} onClick={onClick} className={iconButtonClass("outline", "sm")}>
      <ArrowUpRight className="size-4" aria-hidden />
    </button>
  );
}
