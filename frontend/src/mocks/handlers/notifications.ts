import { http, HttpResponse } from "msw";
import type { NotificationItem, OverdueBill } from "@/lib/api/notifications";
import { problem } from "./problem";

export const notificationMock = { items: [] as NotificationItem[], terlambat: [] as OverdueBill[] };

export function resetNotificationMock() {
  notificationMock.items = [];
  notificationMock.terlambat = [];
}

export function makeNotification(over: Partial<NotificationItem> = {}): NotificationItem {
  return {
    id: "n-1",
    tipe: "jp_setor",
    judul: "Setoran baru",
    pesan: "Budi setor Rp500.000 ke 🏝️ Liburan Bali.",
    link: "/join-plan/jp-1",
    dibaca: false,
    dibuat: "2026-12-03T10:00:00+07:00",
    ...over,
  };
}

const unread = () => notificationMock.items.filter((n) => !n.dibaca).length;

export const notificationHandlers = [
  http.get("*/api/notifications/unread-count", () => HttpResponse.json({ belumDibaca: unread(), terlambat: notificationMock.terlambat.length })),
  http.get("*/api/notifications", () => HttpResponse.json({ items: notificationMock.items.slice(0, 30), belumDibaca: unread(), terlambat: notificationMock.terlambat })),
  http.post("*/api/notifications/read-all", () => {
    for (const n of notificationMock.items) n.dibaca = true;
    return new HttpResponse(null, { status: 204 });
  }),
  http.post("*/api/notifications/:id/read", ({ params }) => {
    const n = notificationMock.items.find((x) => x.id === params.id);
    if (!n) return problem(404, "NOT_FOUND", "Data tidak ditemukan.");
    n.dibaca = true;
    return new HttpResponse(null, { status: 204 });
  }),
];
