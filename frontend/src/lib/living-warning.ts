import { formatRupiah } from "@/lib/format";
import { formatMonth } from "@/lib/month";
import type { LivingPeringatan } from "@/lib/api/living-cost";

export function warningText(w: LivingPeringatan): string {
  return `Sisa untuk hidup ${formatMonth(w.bulan)} ${formatRupiah(w.sisaUntukHidup)}, kurang ${formatRupiah(w.kurang)} dari estimasi biaya hidup.`;
}
