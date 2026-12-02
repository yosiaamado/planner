import { formatDateShort } from "@/lib/month";

export const dayMonth = (d: string) => formatDateShort(d).replace(/ \d{4}$/, "");

export function periodLabel(mulai: string, selesai: string): string {
  return `${dayMonth(mulai)} – ${dayMonth(selesai)}`;
}
