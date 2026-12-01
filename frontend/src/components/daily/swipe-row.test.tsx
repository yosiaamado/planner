import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { DailyEntry } from "@/lib/api/daily";
import { SwipeRow } from "./swipe-row";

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

const entry: DailyEntry = {
  id: "d-1", kind: "expense", tanggal: "2026-12-10", bulan: "2026-12", nominal: 45000, catatan: "Makan siang", categoryId: "c-makan", categoryName: "Makan",
  categoryIcon: "utensils", categoryWarna: "#F97316", platformId: "p-biaya", createdAt: "2026-12-10T12:00:00+07:00", updatedAt: "2026-12-10T12:00:00+07:00",
};
const touch = { pointerId: 1, pointerType: "touch" };

describe("SwipeRow", () => {
  it("puts the settle transition back when a tap ends without the gesture locking to the x axis", () => {
    render(<SwipeRow entry={entry} open={false} onOpenChange={() => {}} onEdit={() => {}} onDelete={() => {}} />);
    const surface = screen.getByText("Makan siang").closest<HTMLElement>(".touch-pan-y")!;
    fireEvent.pointerDown(surface, { clientX: 100, clientY: 20, ...touch });
    expect(surface.style.transition).toBe("none");
    fireEvent.pointerUp(surface, { clientX: 100, clientY: 20, ...touch });
    expect(surface.style.transition).not.toBe("none");
    expect(surface.style.transform).toBe("translateX(0px)");
  });

  it.each(["Edit", "Hapus"])("moves focus to the Aksi button before %s closes the actions panel", async (name) => {
    const onEdit = vi.fn();
    const onDelete = vi.fn();
    render(<SwipeRow entry={entry} open onOpenChange={() => {}} onEdit={onEdit} onDelete={onDelete} />);
    await userEvent.setup().click(screen.getByRole("button", { name }));
    expect(screen.getByRole("button", { name: /^Aksi Makan siang/ })).toHaveFocus();
    expect(name === "Edit" ? onEdit : onDelete).toHaveBeenCalled();
  });
});
