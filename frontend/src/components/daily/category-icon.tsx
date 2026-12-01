import { Baby, Banknote, Bus, CircleEllipsis, Coffee, Dog, Fuel, Gamepad2, Gift, GraduationCap, HeartPulse, House, Phone, Plane, Shirt, ShoppingBag, Sparkles, Utensils, Wallet, Zap, type LucideIcon } from "lucide-react";
import type { DailyIcon } from "@/lib/api/daily";
import { cn } from "@/lib/utils";

const ICONS: Record<DailyIcon, LucideIcon> = {
  utensils: Utensils, bus: Bus, "shopping-bag": ShoppingBag, "gamepad-2": Gamepad2, "heart-pulse": HeartPulse, "circle-ellipsis": CircleEllipsis,
  wallet: Wallet, banknote: Banknote, coffee: Coffee, home: House, gift: Gift, fuel: Fuel, shirt: Shirt, baby: Baby,
  "graduation-cap": GraduationCap, plane: Plane, phone: Phone, zap: Zap, dog: Dog, sparkles: Sparkles,
};

export function CategoryIcon({ icon, warna, className }: { icon: DailyIcon; warna: string; className?: string }) {
  const Icon = ICONS[icon] ?? CircleEllipsis;
  return (
    <span
      aria-hidden
      className={cn("flex size-10 shrink-0 items-center justify-center rounded-full", className)}
      style={{ color: warna, backgroundColor: `color-mix(in srgb, ${warna} 16%, transparent)` }}
    >
      <Icon className="size-5" />
    </span>
  );
}

export const DAILY_ICON_NAMES = Object.keys(ICONS) as DailyIcon[];
