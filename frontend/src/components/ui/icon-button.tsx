import Link from "next/link";
import { forwardRef } from "react";
import { cn } from "@/lib/utils";

type Variant = "outline" | "ghost" | "accent";
type Size = "sm" | "md";

const VARIANTS: Record<Variant, string> = {
  outline: "border border-border-strong text-muted hover:bg-surface-2 hover:text-text",
  ghost: "text-muted hover:bg-surface-2 hover:text-text",
  accent: "bg-accent text-accent-fg shadow-[0_6px_20px_-8px_var(--accent)] hover:brightness-110",
};

// "sm" is 36px visually; the pseudo-element grows the hit area to 44px.
const SIZES: Record<Size, string> = {
  sm: "size-9 after:absolute after:-inset-1 after:content-['']",
  md: "size-11",
};

export function iconButtonClass(variant: Variant = "outline", size: Size = "md", className?: string) {
  return cn(
    "relative inline-flex shrink-0 items-center justify-center rounded-full transition-[background-color,color,transform,filter] duration-150 active:scale-90 disabled:pointer-events-none disabled:opacity-50",
    VARIANTS[variant],
    SIZES[size],
    className,
  );
}

type Common = { label: string; variant?: Variant; size?: Size; className?: string; children: React.ReactNode };

export const IconButton = forwardRef<HTMLButtonElement, Common & Omit<React.ButtonHTMLAttributes<HTMLButtonElement>, "children" | "className">>(
  function IconButton({ label, variant, size, className, children, type = "button", ...props }, ref) {
    return (
      <button ref={ref} type={type} aria-label={label} className={iconButtonClass(variant, size, className)} {...props}>
        {children}
      </button>
    );
  },
);

export function IconLink({ label, variant, size, className, children, href }: Common & { href: string }) {
  return (
    <Link href={href} aria-label={label} className={iconButtonClass(variant, size, className)}>
      {children}
    </Link>
  );
}
