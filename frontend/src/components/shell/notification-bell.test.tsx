import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { makeNotification, notificationMock, resetNotificationMock } from "@/mocks/handlers/notifications";
import { renderWithClient } from "@/test/render";
import { NotificationBell } from "./notification-bell";

const push = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ push, replace: vi.fn() }) }));

beforeEach(() => {
  resetNotificationMock();
  push.mockClear();
});

const many = (n: number) => Array.from({ length: n }, (_, i) => makeNotification({ id: `n-${i + 1}` }));

describe("NotificationBell", () => {
  it("shows the unread count, hides it at 0 and caps at 9+", async () => {
    notificationMock.items = many(3);
    const { unmount } = renderWithClient(<NotificationBell />);
    expect(await screen.findByTestId("notif-badge")).toHaveTextContent("3");
    unmount();

    resetNotificationMock();
    const zero = renderWithClient(<NotificationBell />);
    await screen.findByRole("button", { name: "Notifikasi" });
    expect(screen.queryByTestId("notif-badge")).not.toBeInTheDocument();
    zero.unmount();

    notificationMock.items = many(12);
    renderWithClient(<NotificationBell />);
    expect(await screen.findByTestId("notif-badge")).toHaveTextContent("9+");
  });

  it("opens an inline panel listing items; clicking one marks it read and navigates", async () => {
    notificationMock.items = [makeNotification(), makeNotification({ id: "n-2", judul: "Anggota baru", pesan: "Budi bergabung ke Liburan Bali.", link: "/join-plan/jp-2", dibaca: true })];
    const user = userEvent.setup();
    renderWithClient(<NotificationBell />);
    await user.click(await screen.findByRole("button", { name: /Notifikasi, 1 belum dibaca/ }));
    expect(await screen.findByText("Setoran baru")).toBeInTheDocument();
    expect(screen.getByText("Anggota baru")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: /Setoran baru/ }));
    expect(push).toHaveBeenCalledWith("/join-plan/jp-1");
    await waitFor(() => expect(notificationMock.items[0].dibaca).toBe(true));
  });

  it("Tandai semua dibaca clears the badge", async () => {
    notificationMock.items = many(2);
    const user = userEvent.setup();
    renderWithClient(<NotificationBell />);
    await user.click(await screen.findByRole("button", { name: /Notifikasi, 2 belum dibaca/ }));
    await user.click(await screen.findByRole("button", { name: "Tandai semua dibaca" }));
    await waitFor(() => expect(screen.queryByTestId("notif-badge")).not.toBeInTheDocument());
    expect(notificationMock.items.every((n) => n.dibaca)).toBe(true);
  });

  it("lists late bills, counts them in the badge and opens the payment form in the bill's own month", async () => {
    notificationMock.terlambat = [{ platformId: "p-a", platformName: "Paylater A", bulan: "2026-12", jatuhTempo: "2026-12-10", sisa: 2650000 }];
    const user = userEvent.setup();
    renderWithClient(<NotificationBell />);
    await user.click(await screen.findByRole("button", { name: "Notifikasi, 1 tagihan lewat jatuh tempo" }));
    expect(screen.getByTestId("notif-badge")).toHaveTextContent("1");
    await user.click(await screen.findByRole("button", { name: /Paylater A.*Jatuh tempo 10 Des/ }));
    const form = await screen.findByRole("dialog", { name: "Catat transaksi" });
    await waitFor(() => expect(within(form).getByLabelText("Nominal")).toHaveValue("2.650.000"));
    expect(within(form).getByLabelText("Bulan anggaran")).toHaveTextContent("Desember 2026");
  });

  it("shows the empty state", async () => {
    const user = userEvent.setup();
    renderWithClient(<NotificationBell />);
    await user.click(await screen.findByRole("button", { name: "Notifikasi" }));
    expect(await screen.findByText("Belum ada notifikasi")).toBeInTheDocument();
  });

  it("jp_undangan with link null shows the hint and does not navigate", async () => {
    notificationMock.items = [makeNotification({ id: "n-9", tipe: "jp_undangan", judul: "Undangan Join Plan", pesan: "Ani mengundang kamu ke Liburan Bali.", link: null })];
    const user = userEvent.setup();
    renderWithClient(<NotificationBell />);
    await user.click(await screen.findByRole("button", { name: /Notifikasi, 1 belum dibaca/ }));
    expect(await screen.findByText("Minta kode undangan ke pemilik.")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: /Undangan Join Plan/ }));
    await waitFor(() => expect(notificationMock.items[0].dibaca).toBe(true));
    expect(push).not.toHaveBeenCalled();
  });

  it.each(["https://evil.example/x", "//evil.example/x", "/\\evil.example"])("never navigates to a non-app link (%s)", async (link) => {
    notificationMock.items = [makeNotification({ id: "n-x", tipe: "jp_setor", judul: "Setoran baru", pesan: "Budi setor Rp1.", link })];
    const user = userEvent.setup();
    renderWithClient(<NotificationBell />);
    await user.click(await screen.findByRole("button", { name: /Notifikasi, 1 belum dibaca/ }));
    await user.click(await screen.findByRole("button", { name: /Setoran baru/ }));
    await waitFor(() => expect(notificationMock.items[0].dibaca).toBe(true));
    expect(push).not.toHaveBeenCalled();
  });
});
