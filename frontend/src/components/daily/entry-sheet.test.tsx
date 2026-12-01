import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { http, HttpResponse } from "msw";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { DailyEntry } from "@/lib/api/daily";
import { todayJakarta } from "@/lib/month";
import { dailyMock, resetDailyMock } from "@/mocks/handlers/daily";
import { server } from "@/mocks/server";
import { renderWithClient } from "@/test/render";
import { EntrySheet } from "./entry-sheet";

beforeEach(() => {
  resetDailyMock();
  localStorage.clear();
});

async function tapDigits(user: ReturnType<typeof userEvent.setup>, keys: string[]) {
  for (const k of keys) await user.click(within(screen.getByRole("group", { name: "Tombol angka" })).getByRole("button", { name: k }));
}

function captureBody(method: "post" | "put", path: string) {
  const seen: { body?: unknown } = {};
  server.use(
    http[method](path, async ({ request }) => {
      seen.body = await request.json();
      return HttpResponse.json({ ...dailyMock.entries[0], id: "d-new" }, { status: method === "post" ? 201 : 200 });
    }),
  );
  return seen;
}

describe("EntrySheet", () => {
  it("builds the amount from the keypad and shows it as rupiah", async () => {
    const user = userEvent.setup();
    renderWithClient(<EntrySheet open onOpenChange={() => {}} />);
    await tapDigits(user, ["4", "5", "000"]);
    expect(screen.getByRole("status")).toHaveTextContent("Rp45.000");
    await user.click(screen.getByRole("button", { name: "Hapus angka" }));
    expect(screen.getByRole("status")).toHaveTextContent("Rp4.500");
  });

  it("ignores digit keys pressed inside the date picker portal", async () => {
    const user = userEvent.setup();
    renderWithClient(<EntrySheet open onOpenChange={() => {}} />);
    await tapDigits(user, ["4"]);
    await user.click(screen.getByLabelText("Tanggal"));
    await user.keyboard("57{Backspace}");
    await user.keyboard("{Escape}");
    expect(screen.getByRole("status")).toHaveTextContent("Rp4");
    expect(screen.getByRole("status")).not.toHaveTextContent("Rp45");
  });

  it("marks the chosen category chip as pressed", async () => {
    const user = userEvent.setup();
    renderWithClient(<EntrySheet open onOpenChange={() => {}} />);
    const makan = await screen.findByRole("button", { name: "Makan" });
    expect(makan).toHaveAttribute("aria-pressed", "false");
    await user.click(makan);
    expect(makan).toHaveAttribute("aria-pressed", "true");
  });

  it("posts the entry per contract and closes", async () => {
    const user = userEvent.setup();
    const onOpenChange = vi.fn();
    const seen = captureBody("post", "*/api/daily/entries");
    renderWithClient(<EntrySheet open onOpenChange={onOpenChange} />);
    await user.click(await screen.findByRole("button", { name: "Makan" }));
    await tapDigits(user, ["4", "5", "000"]);
    await user.type(screen.getByLabelText("Catatan"), "Makan siang");
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false));
    expect(seen.body).toEqual({ tanggal: todayJakarta(), nominal: 45000, categoryId: "c-makan", catatan: "Makan siang" });
  });

  it("switches chips to income categories with the Pemasukan toggle", async () => {
    const user = userEvent.setup();
    renderWithClient(<EntrySheet open onOpenChange={() => {}} />);
    await screen.findByRole("button", { name: "Makan" });
    await user.click(screen.getByRole("radio", { name: "Pemasukan" }));
    expect(await screen.findByRole("button", { name: "Pemasukan" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Makan" })).not.toBeInTheDocument();
  });

  it("keeps Simpan disabled while the amount is 0", async () => {
    const user = userEvent.setup();
    renderWithClient(<EntrySheet open onOpenChange={() => {}} />);
    await user.click(await screen.findByRole("button", { name: "Makan" }));
    const save = screen.getByRole("button", { name: "Simpan" });
    expect(save).toBeDisabled();
    await tapDigits(user, ["0", "000"]);
    expect(save).toBeDisabled();
    await tapDigits(user, ["7"]);
    expect(save).toBeEnabled();
  });

  it("sends catatan as null when an edited note is cleared", async () => {
    const user = userEvent.setup();
    const entry: DailyEntry = dailyMock.entries.find((e) => e.catatan)!;
    const seen = captureBody("put", `*/api/daily/entries/${entry.id}`);
    const onOpenChange = vi.fn();
    renderWithClient(<EntrySheet open onOpenChange={onOpenChange} entry={entry} />);
    const note = screen.getByLabelText("Catatan");
    expect(note).toHaveValue(entry.catatan);
    await user.clear(note);
    await user.click(await screen.findByRole("button", { name: "Simpan" }));
    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false));
    expect(seen.body).toMatchObject({ catatan: null, nominal: entry.nominal, categoryId: entry.categoryId });
  });

  it("keeps the input and shows the server message when saving fails", async () => {
    const user = userEvent.setup();
    server.use(
      http.post("*/api/daily/entries", () =>
        HttpResponse.json(
          { code: "DAILY_PLATFORM_NOT_SET", title: "x", status: 422, detail: "Platform pengeluaran harian belum diatur." },
          { status: 422, headers: { "Content-Type": "application/problem+json" } },
        ),
      ),
    );
    renderWithClient(<EntrySheet open onOpenChange={() => {}} />);
    await user.click(await screen.findByRole("button", { name: "Makan" }));
    await tapDigits(user, ["9"]);
    await user.click(screen.getByRole("button", { name: "Simpan" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Platform pengeluaran harian belum diatur.");
    expect(screen.getByRole("status")).toHaveTextContent("Rp9");
  });
});
