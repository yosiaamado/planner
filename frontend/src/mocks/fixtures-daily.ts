import type { DailyCategory, DailyEntry, DailyLinks } from "@/lib/api/daily";
import { budgetMonthOf } from "@/lib/budget-month";
import { settings } from "./fixtures";
import { addDays, todayJakarta } from "@/lib/month";

export const DAILY_BUDGET = 2_400_000;

export const dailyLinks: DailyLinks = {
  expense: { platformId: "p-biaya", name: "Biaya hidup", jenis: "pengeluaran_rutin", persisted: true },
  income: { platformId: "p-lain", name: "Pemasukan lain", jenis: "pemasukan_tambahan", persisted: true },
};

export function makeDailyCategories(): DailyCategory[] {
  const c = (id: string, kind: DailyCategory["kind"], name: string, icon: DailyCategory["icon"], warna: string, sortOrder: number): DailyCategory => ({
    id, kind, name, icon, warna, sortOrder, isArchived: false, entryCount: 0,
  });
  return [
    c("c-makan", "expense", "Makan", "utensils", "#F97316", 1),
    c("c-transport", "expense", "Transport", "bus", "#0EA5E9", 2),
    c("c-belanja", "expense", "Belanja", "shopping-bag", "#A855F7", 3),
    c("c-hiburan", "expense", "Hiburan", "gamepad-2", "#EC4899", 4),
    c("c-kesehatan", "expense", "Kesehatan", "heart-pulse", "#22C55E", 5),
    c("c-lainnya", "expense", "Lainnya", "circle-ellipsis", "#94A3B8", 6),
    c("c-pemasukan", "income", "Pemasukan", "wallet", "#22C55E", 1),
    c("c-lainnya-in", "income", "Lainnya", "circle-ellipsis", "#94A3B8", 2),
  ];
}

export function makeDailyEntries(categories: DailyCategory[]): DailyEntry[] {
  const today = todayJakarta();
  const cat = (id: string) => categories.find((c) => c.id === id)!;
  let n = 0;
  const e = (daysAgo: number, categoryId: string, nominal: number, catatan: string | null, time: string): DailyEntry => {
    const c = cat(categoryId);
    const tanggal = addDays(today, -daysAgo);
    return {
      id: `d-${++n}`, kind: c.kind, tanggal, bulan: budgetMonthOf(tanggal, settings.tanggalBatasGaji), nominal, catatan,
      categoryId, categoryName: c.name, categoryIcon: c.icon, categoryWarna: c.warna,
      platformId: c.kind === "expense" ? "p-biaya" : "p-lain",
      createdAt: `${tanggal}T${time}:00+07:00`, updatedAt: `${tanggal}T${time}:00+07:00`,
    };
  };
  return [
    e(0, "c-makan", 25_000, "Sarapan bubur", "07:40"),
    e(0, "c-transport", 20_000, "Ojek ke kantor", "08:10"),
    e(1, "c-makan", 38_000, "Makan siang", "12:30"),
    e(1, "c-belanja", 120_000, "Sabun dan sampo", "18:05"),
    e(2, "c-hiburan", 75_000, "Nonton", "20:00"),
    e(3, "c-pemasukan", 150_000, "Jual barang bekas", "10:15"),
    e(4, "c-makan", 52_000, null, "13:00"),
  ];
}
