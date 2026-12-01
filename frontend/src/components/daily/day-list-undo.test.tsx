import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { DailyDay } from "@/lib/api/daily";
import { dailyMock, resetDailyMock } from "@/mocks/handlers/daily";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { DayList } from "./day-list";

const toast = vi.hoisted(() => ({ success: vi.fn(), error: vi.fn() }));
vi.mock("sonner", () => ({ toast }));
vi.mock("./entry-sheet", () => ({
  EntrySheet: ({ open, entry, onOpenChange }: { open: boolean; entry?: { id: string }; onOpenChange: (o: boolean) => void }) => (
    <div data-testid="entry-sheet" data-open={String(open)} data-entry={entry?.id ?? ""}>
      <button onClick={() => onOpenChange(false)}>tutup sheet</button>
    </div>
  ),
}));

const entry = {
  id: "d-1", kind: "expense" as const, tanggal: "2026-12-10", bulan: "2026-12", nominal: 45000, catatan: "Makan siang", categoryId: "c-makan", categoryName: "Makan",
  categoryIcon: "utensils" as const, categoryWarna: "#F97316", platformId: "p-biaya", createdAt: "2026-12-10T12:00:00+07:00", updatedAt: "2026-12-10T12:00:00+07:00",
};
const days: DailyDay[] = [{ tanggal: "2026-12-10", expense: 45000, income: 0, entries: [entry] }];

beforeEach(() => {
  resetDailyMock();
  dailyMock.entries = [{ ...entry }];
  toast.success.mockClear();
  toast.error.mockClear();
});

describe("DayList", () => {
  it("reports a failed undo even after the list has unmounted", async () => {
    const user = userEvent.setup();
    const { unmount } = renderWithClient(<DayList days={days} today="2026-12-10" />);
    await user.click(screen.getByRole("button", { name: /^Aksi Makan siang/ }));
    await user.click(screen.getByRole("button", { name: "Hapus" }));
    const dialog = await screen.findByRole("dialog", { name: "Hapus catatan?" });
    await user.click(within(dialog).getByRole("button", { name: "Hapus" }));
    await waitFor(() => expect(toast.success).toHaveBeenCalled());
    const undo = toast.success.mock.calls[0][1].action.onClick as () => void;

    unmount();
    server.use(http.post("*/api/daily/entries", () => HttpResponse.json({ title: "Gagal", status: 500, code: "SERVER" }, { status: 500 })));
    undo();
    await waitFor(() => expect(toast.error).toHaveBeenCalled());
  });

  it("restores the deleted entry through undo", async () => {
    const user = userEvent.setup();
    renderWithClient(<DayList days={days} today="2026-12-10" />);
    await user.click(screen.getByRole("button", { name: /^Aksi Makan siang/ }));
    await user.click(screen.getByRole("button", { name: "Hapus" }));
    await user.click(within(await screen.findByRole("dialog", { name: "Hapus catatan?" })).getByRole("button", { name: "Hapus" }));
    await waitFor(() => expect(toast.success).toHaveBeenCalled());
    toast.success.mock.calls[0][1].action.onClick();
    await waitFor(() => expect(dailyMock.entries).toHaveLength(1));
  });

  it("keeps the edited entry on the sheet while it closes", async () => {
    const user = userEvent.setup();
    renderWithClient(<DayList days={days} today="2026-12-10" />);
    await user.click(screen.getByText("Makan siang"));
    expect(screen.getByTestId("entry-sheet")).toHaveAttribute("data-open", "true");
    await user.click(screen.getByRole("button", { name: "tutup sheet" }));
    expect(screen.getByTestId("entry-sheet")).toHaveAttribute("data-open", "false");
    expect(screen.getByTestId("entry-sheet")).toHaveAttribute("data-entry", "d-1");
  });
});
