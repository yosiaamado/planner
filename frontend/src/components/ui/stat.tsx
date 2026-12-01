import { Badge, type Tone } from "./badge";
import { AnimatedNumber, CurrencyText } from "./animated-number";
import { cn } from "@/lib/utils";

type Delta = { label: string; tone: Tone; trend?: "up" | "down" };

export function Stat({
  label,
  amount,
  format,
  value,
  delta,
  caption,
  negative,
  size = "lg",
  className,
}: {
  label: string;
  /** Numeric figure that counts up; pass `format` with it. */
  amount?: number;
  format?: (n: number) => string;
  /** Pre-formatted figure when there is nothing to animate. */
  value?: string;
  delta?: Delta;
  caption?: React.ReactNode;
  negative?: boolean;
  size?: "md" | "lg";
  className?: string;
}) {
  return (
    <div className={cn("min-w-0", className)}>
      <p className="text-sm font-medium text-muted">{label}</p>
      <div className="mt-3 flex flex-wrap items-center gap-x-3 gap-y-2">
        <p
          className={cn(
            "font-light tracking-tight tabular-nums",
            size === "lg" ? "text-4xl sm:text-[2.5rem] sm:leading-none" : "text-3xl",
            negative && "text-danger",
          )}
        >
          {amount !== undefined && format ? <AnimatedNumber value={amount} format={format} /> : <CurrencyText text={value ?? ""} />}
        </p>
        {delta ? (
          <Badge tone={delta.tone} trend={delta.trend}>
            {delta.label}
          </Badge>
        ) : null}
      </div>
      {caption ? <p className="mt-3 text-sm text-muted">{caption}</p> : null}
    </div>
  );
}
