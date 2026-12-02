import { Check } from "lucide-react";
import { forwardRef } from "react";
import { cn } from "@/lib/utils";

export type RoundCheckTone = "default" | "belum" | "sebagian" | "penuh";
type Size = "sm" | "md";

const DISC: Record<RoundCheckTone, { off: string; on: string }> = {
  default: { off: "border-muted group-hover:border-text", on: "border-accent bg-accent text-accent-fg" },
  belum: { off: "border-muted group-hover:border-text", on: "border-muted" },
  sebagian: { off: "border-check-partial bg-check-partial text-white", on: "border-check-partial bg-check-partial text-white" },
  penuh: { off: "border-check-done bg-check-done text-white", on: "border-check-done bg-check-done text-white" },
};

const DISC_SIZE: Record<Size, string> = { sm: "size-5", md: "size-6" };
const ICON_SIZE: Record<Size, string> = { sm: "size-3", md: "size-3.5" };

type Props = {
  checked: boolean;
  onCheckedChange?: (v: boolean) => void;
  label: string;
  disabled?: boolean;
  tone?: RoundCheckTone;
  size?: Size;
  className?: string;
} & Omit<React.ButtonHTMLAttributes<HTMLButtonElement>, "onChange" | "role" | "children" | "className" | "disabled" | "aria-label" | "aria-checked">;

function Disc({ checked, tone, size }: { checked: boolean; tone: RoundCheckTone; size: Size }) {
  const filled = tone === "sebagian" || tone === "penuh" || (tone === "default" && checked);
  const style = DISC[tone][checked || filled ? "on" : "off"];
  return (
    <span
      aria-hidden
      data-tone={tone}
      className={cn("flex items-center justify-center rounded-full border-2 transition-[background-color,border-color,color,transform] duration-150", DISC_SIZE[size], style)}
    >
      {filled ? <Check className={ICON_SIZE[size]} strokeWidth={3.5} /> : null}
    </span>
  );
}

// The 32px button (44px on touch) is the hit area; the visible disc stays 20/24px.
const HIT = "inline-flex size-8 shrink-0 items-center justify-center rounded-full pointer-coarse:size-11";

export const RoundCheck = forwardRef<HTMLButtonElement, Props>(function RoundCheck(
  { checked, onCheckedChange, label, disabled, tone = "default", size = "sm", className, ...rest },
  ref,
) {
  if (!onCheckedChange) {
    return (
      <span role="img" aria-label={label} className={cn(HIT, "cursor-default", className)}>
        <Disc checked={checked} tone={tone} size={size} />
      </span>
    );
  }
  return (
    <button
      {...rest}
      ref={ref}
      type="button"
      role="checkbox"
      aria-checked={tone === "sebagian" && !checked ? "mixed" : checked}
      aria-label={label}
      disabled={disabled}
      onClick={(e) => {
        rest.onClick?.(e);
        if (!e.defaultPrevented) onCheckedChange(!checked);
      }}
      className={cn("group cursor-pointer disabled:cursor-not-allowed disabled:opacity-60 active:[&>span]:scale-90", HIT, className)}
    >
      <Disc checked={checked} tone={tone} size={size} />
    </button>
  );
});
