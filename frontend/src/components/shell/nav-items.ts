import { Building2, CalendarCheck, CalendarDays, ChartColumn, ChartPie, Ellipsis, FlaskConical, History, Landmark, PiggyBank, LayoutDashboard, Repeat, Settings, SquarePen, Tags, Users, type LucideIcon } from "lucide-react";
import type { AppMode } from "@/lib/app-mode";

export type NavItem = { href: string; label: string; icon: LucideIcon; description?: string };

export const MAIN_NAV: NavItem[] = [
  { href: "/", label: "Dashboard", icon: LayoutDashboard },
  { href: "/rencana", label: "Rencana", icon: CalendarDays },
  { href: "/catat", label: "Catat", icon: SquarePen },
  { href: "/summary", label: "Summary", icon: ChartColumn },
  { href: "/lainnya", label: "Lainnya", icon: Ellipsis },
];

export const MORE_NAV: NavItem[] = [
  { href: "/pinjaman", label: "Pinjaman", icon: Landmark, description: "Pinjaman aktif, rencana, dan biayanya" },
  { href: "/tabungan", label: "Tabungan", icon: PiggyBank, description: "Setor, tarik, dan saldo tabungan" },
  { href: "/biaya-tetap", label: "Biaya tetap", icon: Repeat, description: "Kos, internet, dan biaya yang sama tiap bulan" },
  { href: "/join-plan", label: "Join Plan", icon: Users, description: "Nabung bareng untuk satu tujuan" },
  { href: "/simulasi", label: "Simulasi", icon: FlaskConical, description: "Coba dan bandingkan pinjaman baru" },
  { href: "/platform", label: "Platform", icon: Building2, description: "Sumber pemasukan, tagihan, dan cicilan" },
  { href: "/riwayat", label: "Riwayat", icon: History, description: "Catatan cicilan sebelum Desember 2026" },
  { href: "/pengaturan", label: "Pengaturan", icon: Settings, description: "Saldo awal, gaji, perangkat, password" },
];

export const DAILY_NAV: NavItem[] = [
  { href: "/daily", label: "Hari ini", icon: CalendarCheck },
  { href: "/daily/ringkasan", label: "Ringkasan", icon: ChartPie },
  { href: "/daily/kategori", label: "Kategori", icon: Tags },
  { href: "/pengaturan", label: "Pengaturan", icon: Settings },
];

export function navFor(mode: AppMode): NavItem[] {
  return mode === "daily" ? DAILY_NAV : MAIN_NAV;
}

export function isActive(pathname: string, href: string): boolean {
  if (href === "/" || href === "/daily") return pathname === href;
  if (href === "/lainnya") return pathname === "/lainnya" || MORE_NAV.some((i) => pathname.startsWith(i.href));
  return pathname === href || pathname.startsWith(href + "/");
}
