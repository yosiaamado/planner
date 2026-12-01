import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import type { DailyDay } from "@/lib/api/daily";
import { dailyMock, resetDailyMock } from "@/mocks/handlers/daily";
import { renderWithClient } from "@/test/render";
import { DayList } from "./day-list";

if (typeof PointerEvent === "undefined") {
  class TestPointerEvent extends MouseEvent {
    pointerId: number;
    pointerType: string;
    constructor(type: string, init: PointerEventInit = {}) {
      super(type, init);
      this.pointerId = init.pointerId ?? 1;
      this.pointerType = init.pointerType ?? "mouse";
    }
  }
  globalThis.PointerEvent = TestPointerEvent as unknown as typeof PointerEvent;
}

const days: DailyDay[] = [
  {
    tanggal: "2026-12-10", expense: 45000, income: 0,
    entries: [
      { id: "d-1", kind: "expense", tanggal: "2026-12-10", bulan: "2026-12", nominal: 45000, catatan: "Makan siang", categoryId: "c-makan", categoryName: "Makan", categoryIcon: "utensils", categoryWarna: "#F97316", platformId: "p-biaya", createdAt: "2026-12-10T12:00:00+07:00", updatedAt: "2026-12-10T12:00:00+07:00" },
    ],
  },
  {
    tanggal: "2026-12-09", expense: 0, income: 150000,
    entries: [
      { id: "d-2", kind: "income", tanggal: "2026-12-09", bulan: "2026-12", nominal: 150000, catatan: null, categoryId: "c-pemasukan", categoryName: "Pemasukan", categoryIcon: "wallet", categoryWarna: "#22C55E", platformId: "p-lain", createdAt: "2026-12-09T10:00:00+07:00", updatedAt: "2026-12-09T10:00:00+07:00" },
    ],
  },
];

beforeEach(() => {
  resetDailyMock();
  dailyMock.entries = [{ ...days[0].entries[0] }];
});

const touch = { pointerId: 1, pointerType: "touch" };

function surfaceOf(text: string) {
  return screen.getByText(text).closest(".touch-pan-y")!;
}

describe("DayList", () => {
  it("groups entries under a day header with signed amounts", () => {
    renderWithClient(<DayList days={days} today="2026-12-10" />);
    expect(screen.getByRole("heading", { name: /Kamis, 10 Desember/ })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: /Rabu, 9 Desember/ })).toBeInTheDocument();
    expect(screen.getByText("-Rp45.000", { selector: "span.tabular-nums" })).toBeInTheDocument();
    expect(screen.getAllByText("+Rp150.000").length).toBeGreaterThan(0);
  });

  it("offers a short day label for phone widths without duplicating the heading name", () => {
    renderWithClient(<DayList days={days} today="2026-12-10" />);
    expect(screen.getByText("Kam, 10 Des")).toHaveAttribute("aria-hidden", "true");
    expect(screen.getByRole("heading", { name: /^Kamis, 10 Desember/ })).toBeInTheDocument();
  });

  it("reveals Edit and Hapus after a left swipe", () => {
    renderWithClient(<DayList days={days} today="2026-12-10" />);
    expect(screen.queryByRole("button", { name: "Hapus" })).not.toBeInTheDocument();
    const el = surfaceOf("Makan siang");
    fireEvent.pointerDown(el, { clientX: 300, clientY: 20, ...touch });
    fireEvent.pointerMove(el, { clientX: 260, clientY: 22, ...touch });
    fireEvent.pointerMove(el, { clientX: 190, clientY: 24, ...touch });
    fireEvent.pointerUp(el, { clientX: 190, clientY: 24, ...touch });
    expect(screen.getByRole("button", { name: "Edit" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Hapus" })).toBeInTheDocument();
  });

  it("does not reveal actions for a mostly vertical drag", () => {
    renderWithClient(<DayList days={days} today="2026-12-10" />);
    const el = surfaceOf("Makan siang");
    fireEvent.pointerDown(el, { clientX: 300, clientY: 20, ...touch });
    fireEvent.pointerMove(el, { clientX: 290, clientY: 90, ...touch });
    fireEvent.pointerUp(el, { clientX: 290, clientY: 90, ...touch });
    expect(screen.queryByRole("button", { name: "Hapus" })).not.toBeInTheDocument();
  });

  it("offers the same actions through the Aksi button and deletes after confirming", async () => {
    const user = userEvent.setup();
    renderWithClient(<DayList days={days} today="2026-12-10" />);
    await user.click(screen.getByRole("button", { name: /^Aksi Makan siang/ }));
    await user.click(screen.getByRole("button", { name: "Hapus" }));
    const dialog = await screen.findByRole("dialog", { name: "Hapus catatan?" });
    expect(dailyMock.entries.some((e) => e.id === "d-1")).toBe(true);
    await user.click(within(dialog).getByRole("button", { name: "Hapus" }));
    await waitFor(() => expect(dailyMock.entries.some((e) => e.id === "d-1")).toBe(false));
  });

  it("keeps the entry when the confirmation is cancelled", async () => {
    const user = userEvent.setup();
    renderWithClient(<DayList days={days} today="2026-12-10" />);
    await user.click(screen.getByRole("button", { name: /^Aksi Makan siang/ }));
    await user.click(screen.getByRole("button", { name: "Hapus" }));
    const dialog = await screen.findByRole("dialog", { name: "Hapus catatan?" });
    await user.click(within(dialog).getByRole("button", { name: "Batal" }));
    expect(dailyMock.entries.some((e) => e.id === "d-1")).toBe(true);
  });
});
